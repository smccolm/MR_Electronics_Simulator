using System.IO.Pipes;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Workshop.Core;

namespace Workshop.Projects;

public static class Bridge
{
    private const PipeOptions Options = PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly;
    private const int Limit = 256*1024;
    private static string Endpoint(string path)
    {
        var full = Path.GetFullPath(path);
        if (OperatingSystem.IsWindows()) full=full.ToUpperInvariant();
        return "mr-lab-"+Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(full)))[..32];
    }

    // A single UTF-8 JSON line per connection. Paths come from the host, never the payload.
    internal static async Task Serve(string path, Func<Request,Reply> run, CancellationToken stop)
    {
        while (!stop.IsCancellationRequested)
        {
            try
            {
                await using var pipe = new NamedPipeServerStream(Endpoint(path),PipeDirection.InOut,1,PipeTransmissionMode.Byte,
                    Options | PipeOptions.FirstPipeInstance);
                await pipe.WaitForConnectionAsync(stop);
                using var limit = CancellationTokenSource.CreateLinkedTokenSource(stop);
                limit.CancelAfter(TimeSpan.FromSeconds(5));
                using var reader = new StreamReader(pipe,Encoding.UTF8,false,4096,true);
                var buffer = new char[4096];
                var line = new StringBuilder();
                while (line.Length<=Limit)
                {
                    int count=await reader.ReadAsync(buffer.AsMemory(),limit.Token);
                    if (count==0) break;
                    int end = Array.IndexOf(buffer,'\n',0,count);
                    line.Append(buffer,0,end<0 ? count : end);
                    if (end<0) continue;
                    var reply = Execute(line.ToString(),run);
                    await pipe.WriteAsync(Encoding.UTF8.GetBytes(Wire.Encode(reply)+"\n"),limit.Token);
                    break;
                }
            }
            catch (OperationCanceledException) { }
            catch (IOException) when (!stop.IsCancellationRequested) { await Task.Delay(25); }
            catch (IOException) { return; }
        }
    }

    private static Reply Execute(string json, Func<Request,Reply> dispatch)
    {
        if (json.Length>Limit) return new(false,"REQUEST_TOO_LARGE");
        try { return dispatch(Wire.Decode<Request>(json)); }
        catch (JsonException) { return new(false,"INVALID_REQUEST"); }
    }

    public static Reply Invoke(string path,string json) => Execute(json,q=>Invoke(path,q));
    public static Reply Invoke(string path,Request request)
    {
        try
        {
            using var owner = new Owner(path);
            return owner.Dispatch(request);
        }
        catch (DomainError e) when (e.Code=="BUSY")
        {
            try { return Forward(path,request).GetAwaiter().GetResult(); }
            catch (Exception ex) when (ex is IOException or OperationCanceledException or TimeoutException or JsonException or UnauthorizedAccessException)
            { return new(false,"BUSY"); }
        }
        catch (DomainError e) { return new(false,e.Code); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
        { return new(false,"FILE_ERROR"); }
    }

    private static async Task<Reply> Forward(string path,Request request)
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(6));
        var token = deadline.Token;
        await using var pipe = new NamedPipeClientStream(".",Endpoint(path),PipeDirection.InOut,Options);
        await pipe.ConnectAsync(2000,token);
        await pipe.WriteAsync(Encoding.UTF8.GetBytes(Wire.Encode(request)+"\n"),token);
        using var reader = new StreamReader(pipe);
        return Wire.Decode<Reply>(await reader.ReadLineAsync(token) ?? throw new IOException());
    }
}

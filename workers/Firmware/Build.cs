using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using Wasmtime;

namespace Workshop.Firmware;

public sealed class FirmwareError(string code) : Exception(code);
public record SourceFiles(string Main,string Io="",string Profile="debug")
{
    public int Hz=>Profile=="debug"?1000000:8000000;
    public string Hash=>Assembler.Hash(Encoding.UTF8.GetBytes("FE310\0"+Profile+"\0"+Main+"\0"+Io));
    public SourceFiles Validate()
    {
        if(Profile is not ("debug" or "fast"))throw new FirmwareError("BUILD_PROFILE");
        if(Main==null || Io==null || Main.Length+Io.Length+1>Assembler.MaxSource ||
            Main.Count(c=>c=='\n')+Io.Count(c=>c=='\n')>=2048)throw new FirmwareError("SOURCE_LIMIT");
        return this;
    }
}

public record Location(string File,int Line,int Column=1);
public record Diagnostic(string Code,string Message,Location At);
public record Toolchain(string Target,string Version,string WorkerHash,string Runtime,int MemoryBytes,ulong Fuel);
public record Binary(SourceFiles Source,Toolchain Tool,string Hash,byte[] Code,Location[] Map)
{
    public uint Word(int i)=>BinaryPrimitives.ReadUInt32LittleEndian(Code.AsSpan(i*4,4));
}
public record BuildResult(Toolchain Tool,string SourceHash,Binary? Image,Diagnostic? Error);

public static class Assembler
{
    public const int MaxSource=16384;
    public const ulong Fuel=8000000;
    public const uint Flash=0x20010000;
    public static string Hash(byte[] bytes)=>Convert.ToHexStringLower(SHA256.HashData(bytes));

    // A fresh store per compile. No host functions, WASI, shared memory, shell,
    // environment or file descriptors. Only this embedded module is compiled.
    private sealed class Worker
    {
        public readonly Engine Engine;
        public readonly Module Module;
        public readonly Toolchain Info;
        public Worker()
        {
            using var stream=typeof(Assembler).Assembly.GetManifestResourceStream("assembler.wasm")!;
            using var bytes=new MemoryStream();
            stream.CopyTo(bytes);
            var wasm=bytes.ToArray();
            Engine=new Engine(new Config().WithFuelConsumption(true));
            Module=Module.FromBytes(Engine,"mr-rv32",wasm);
            if(Module.Imports.Count!=0)throw new FirmwareError("WORKER_IMPORT");
            Info=new("HiFive1 Rev B / FE310-G002","MR RV32 assembler 1",Hash(wasm),"Wasmtime 51.0.2",262144,Fuel);
        }
    }
    private static readonly Lazy<Worker> Sandbox=new(()=>new());
    public static Toolchain Info=>Sandbox.Value.Info;
    private static readonly string[] Messages=["","Expected a comma or parenthesis","Token exceeds 47 characters",
        "Expected an operand","Unknown register","Expected decimal or hexadecimal integer","Immediate out of range",
        "Unknown label","Program exceeds 1024 words","Unknown CSR","Unsupported instruction","Invalid or duplicate label",
        "Too many labels","Unexpected trailing input","Source too large","No instructions"];

    public static BuildResult Build(SourceFiles files)
    {
        files.Validate();
        var worker=Sandbox.Value;
        var source=files.Main+"\n"+files.Io;
        int mainLines=files.Main.Count(c=>c=='\n')+1;
        Location At(int line,int column=1)=>line<=mainLines?new("main.s",line,column):new("io.s",line-mainLines,column);
        BuildResult Fail(string code,string message,Location at)=>new(worker.Info,files.Hash,null,new(code,message,at));
        int row=1,col=1;
        foreach(char c in source)
        {
            if(c=='\n'){row++;col=1;continue;}
            if(c!='\t' && c!='\r' && (c<' ' || c>'~'))return Fail("SOURCE_CHARACTER","Use ASCII source text",At(row,col));
            col++;
        }
        try
        {
            using var store=new Store(worker.Engine){Fuel=Fuel};
            using var linker=new Linker(worker.Engine);
            var guest=linker.Instantiate(store,worker.Module);
            var memory=guest.GetMemory("memory")!;
            int input=guest.GetFunction<int>("input")!();
            int output=guest.GetFunction<int>("output")!();
            Encoding.ASCII.GetBytes(source,memory.GetSpan(input,source.Length));
            guest.GetAction<int>("assemble")!(source.Length);
            int Int(int offset)=>BinaryPrimitives.ReadInt32LittleEndian(memory.GetSpan(output+offset*4,4));
            int error=Int(0);
            if(error!=0)return Fail("ASM"+error.ToString("D2"),Messages[error],At(Int(1),Int(2)));
            int count=Int(3);
            if(count is <1 or >1024)throw new FirmwareError("INVALID_IMAGE");
            byte[] code=memory.GetSpan(output+16,count*4).ToArray();
            var map=Enumerable.Range(0,count).Select(i=>At(Int(1028+i))).ToArray();
            return new(worker.Info,files.Hash,new(files,worker.Info,Hash(code),code,map),null);
        }
        catch(TrapException){return Fail("WORKER_LIMIT","Assembler instruction or memory limit",At(1));}
    }
}

using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Workshop.Core.Bench8;

public record Diagnostic(string Code,int Line,string Detail,int? Column=null,int? Length=null);
public record Rom(string Source,ushort[] Words,int[] Lines,string Hash,int? Revision=null);
public record Result(Rom? Image,Diagnostic? Error);
public record Listing(int Address,int Word,int Line,string Text);

public static class Assembler
{
    public const int MaxChars=8192;
    // The numeric index is the high byte of a ROM word. Do not reorder.
    public static readonly string[] Ops=[
        "NOP","LOADI","ADDI","OUT","HALT","LOAD","STORE","SUBI",
        "ANDI","ORI","XORI","SHL","SHR","JMP","JZ","JNZ",
        "JC","IN","ADD","SUB","LDXI","TAX","TXA","INCX",
        "DECX","LOADX","STOREX","CALL","RET","CMPI","JNC","NOT"];
    private static bool Bare(int op)=>op is 0 or 4 or 11 or 12 or 21 or 22 or 23 or 24 or 25 or 26 or 28 or 31;
    public static string? Fault(int op,int arg,bool system=false)
    {
        if(op>=Ops.Length)return "ILLEGAL_OPCODE";
        if(Bare(op) && arg!=0)return "RESERVED_OPERAND";
        if(op==3 && arg>1 || op==17 && arg!=1 && !(system && arg==2))return "INVALID_PORT";
        return null;
    }

    public static string Describe(int word,bool system=false)
    {
        int op=word>>8,n=word&255;
        return Fault(op,n,system)!=null?$".WORD 0x{word:X4}":Ops[op]+(Bare(op)?"":$" 0x{n:X2}");
    }
    public static Listing[] Disassemble(Rom image)=>image.Words.Select((w,i)=>
        new Listing(i,w,image.Lines[i],Describe(w,image.Revision==2))).ToArray();
    public static string Hash(byte[] bytes)=>Convert.ToHexStringLower(SHA256.HashData(bytes));
    public static string Check(string? source)
    {
        if(source==null || source.Length>MaxChars || source.Count(c=>c=='\n')>=512)
            throw new DomainError("COMPUTER_SOURCE_LIMIT");
        return source;
    }

    private static bool Name(string token)=>token.Length is >0 and <=32 && char.IsAsciiLetter(token[0]) &&
        token.All(c=>char.IsAsciiLetterOrDigit(c)||c=='_');

    public static Result Build(string source,bool system=false)
    {
        var lines=Check(source).Split('\n');
        var labels=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
        var code=new List<(int Row,string[] Fields)>();
        static Result Fail(string id,int line,string text)=>new(null,new(id,line,text));
        for(int i=0;i<lines.Length;i++)
        {
            if(lines[i].Any(c=>c is not ('\t' or '\r') && (c<32 || c>126)))
                return Fail("SOURCE_CHARACTER",i+1,"Use printable ASCII.");
            string txt=lines[i].Split(';','#')[0].Trim();
            int colon=txt.IndexOf(':');
            if(colon>=0)
            {
                var label=txt[..colon].Trim();
                if(!Name(label) || !labels.TryAdd(label,code.Count))
                    return Fail("LABEL",i+1,"Invalid or repeated label.");
                txt=txt[(colon+1)..].Trim();
            }
            if(txt=="")continue;
            if(code.Count==256)return Fail("ROM_FULL",i+1,"ROM holds 256 words.");
            code.Add((i+1,txt.Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries)));
        }
        if(code.Count==0)return Fail("EMPTY_ROM",1,"Enter an instruction.");
        var words=new List<ushort>();
        var bytes=new List<byte>();
        foreach(var (row,fields) in code)
        {
            string mnemonic=fields[0].ToUpperInvariant();
            int op=Array.IndexOf(Ops,mnemonic);
            bool raw=mnemonic==".WORD";
            if(!raw && op<0)return Fail("OPCODE",row,"Unknown instruction: "+mnemonic);
            if(fields.Length!=(Bare(op)?1:2))
                return Fail("OPERANDS",row,Bare(op)?"Remove the operand.":"Expected one operand.");
            int n=0;
            if(fields.Length>1)
            {
                string term=fields[1];
                bool hex=term.StartsWith("0x",StringComparison.OrdinalIgnoreCase);
                if(!labels.TryGetValue(term,out n) &&
                   !int.TryParse(hex?term[2..]:term,hex?NumberStyles.AllowHexSpecifier:NumberStyles.None,CultureInfo.InvariantCulture,out n))
                    return Fail("OPERAND",row,"Expected a number or defined label.");
                if(n<0 || n>(raw?65535:255))return Fail("RANGE",row,raw?"Use a 16-bit word.":"Use an 8-bit operand.");
            }
            if(!raw && Fault(op,n,system) is string error)return Fail(error,row,system?"OUT supports 0 and 1. IN uses 1 or 2.":"OUT supports 0 and 1. IN uses 1.");
            ushort word=(ushort)(raw?n:op*256+n);
            words.Add(word);bytes.Add((byte)(word>>8));bytes.Add((byte)word);
        }
        return new(new(source,[..words],code.Select(x=>x.Row).ToArray(),Hash([..bytes]),system?2:null),null);
    }
}

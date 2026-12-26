using System.Text;

namespace Workshop.Core.Bench8;

public record WordSource(int Address,Site At,string Role,Site[] Related);
public record ByteInfo(string Target,string Version,string Profile,string Source,string SourceHash,
    Dictionary<string,int> Variables,int Spills,WordSource[] Map)
{
    public int Resolve(int line,int? column)
    {
        if(line<1 || column is <1)throw new DomainError("SOURCE_LOCATION");
        var found=Map.FirstOrDefault(w=>w.At.Line==line && (column==null || w.At.Contains(line,column.Value)));
        found??=Map.FirstOrDefault(w=>w.Related.Any(s=>s.Line==line && (column==null || s.Contains(line,column.Value))));
        return found?.Address??throw new DomainError("NO_SOURCE_WORD","Select an operator, name, keyword or byte.");
    }
}
public record ByteResult(Rom? Program,ByteInfo? Info,Diagnostic? Error);

// Postfix IR for the compact profile. Pure literal subtrees collapse to
// one value. Ordered reads, stores and control flow stay in source order.
internal static class Postfix
{
    private readonly record struct Term(Expr? Leaf,Token? Operator);
    public static Site[] Sites(Expr x)=>x is Number {Folded:{} sites}?[x.At,..sites]:[x.At];
    public static Expr Reduce(Expr root)
    {
        var terms=new List<Term>();
        void Visit(Expr x)
        {
            if(x is BinaryExpr b){Visit(b.Left);Visit(b.Right);terms.Add(new(null,b.Operator));}
            else terms.Add(new(x,null));
        }
        Visit(root);
        var stack=new Stack<Expr>();
        foreach(var term in terms)
        {
            if(term.Leaf!=null){stack.Push(term.Leaf);continue;}
            var right=stack.Pop();var left=stack.Pop();var op=term.Operator!.Value;
            if(left is Number a && right is Number b)
            {
                int value=op.Text=="+"?a.Value+b.Value:a.Value-b.Value;
                stack.Push(new Number(op.At,value&255,[..Sites(a),..Sites(b)]));
            }
            else stack.Push(new BinaryExpr(op,left,right));
        }
        return stack.Pop();
    }
}

public static class ByteCompiler
{
    public const int VariableCount=192,SpillCount=32;
    public const string Version="Bench-8 Byte 1.0",Target="Bench-8/1";
    public static readonly string[] Examples=["Carry","Counter","Echo"];
    public static string Example(string? name)=>name switch
    {
        "Carry"=>"out(15 + 1)",
        "Counter"=>"""
            n = 0
            while n < 8 {
                out(n)
                print(48 + n)
                n = n + 1
            }
            """,
        "Echo"=>"""
            ch = key()
            while ch != 10 {
                out(ch)
                print(ch)
                ch = key()
            }
            """,
        _=>throw new DomainError("COMPUTER_EXAMPLE")
    };

    public static string Profile(string name)=>name is "learn" or "compact"?name:throw new DomainError("BYTE_PROFILE");

    public static ByteResult Compile(string source,string profile="learn")
    {
        try
        {
            var tree=Parser.Parse(source);
            return new Emitter(tree,Profile(profile)).Build(source);
        }
        catch(CompileIssue e){return new(null,null,e.Error);}
    }

    private sealed class Emitter(Syntax syntax,string profile)
    {
        private readonly List<string> lines=[];
        private readonly List<WordSource> map=[];
        private int labels,spills;
        private string Label()=>"B"+labels++;
        private void Mark(string label)=>lines.Add(label+":");
        private Expr Prepare(Expr expr)=>profile=="compact"?Postfix.Reduce(expr):expr;

        private void Emit(string code,Site at,string role,params Site[] also)
        {
            if(map.Count==256)throw new CompileIssue("ROM_FULL",at,"Program exceeds 256 ROM words.");
            lines.Add(code);
            map.Add(new(map.Count,at,role,also));
        }
        private string Temp(int depth,Site at)
        {
            if(depth>=SpillCount)throw new CompileIssue("SPILL_FULL",at,"Expression needs more than 32 temporary bytes.");
            spills=Math.Max(spills,depth+1);
            return $"0x{VariableCount+depth:X2}";
        }
        private string Address(string name)=>$"0x{syntax.Symbols[name]:X2} ; {name}";
        private void Value(Expr value,int depth=0)
        {
            switch(value)
            {
                case Number n:Emit($"LOADI 0x{n.Value:X2}",n.At,n.Folded==null?"literal":"folded",n.Folded??[]);break;
                case Variable v:Emit("LOAD "+Address(v.Name),v.At,"load");break;
                case ReadKey k:Emit("IN 1",k.At,"key");break;
                case BinaryExpr b:Combine(b.Left,b.Operator,b.Right,depth,false);break;
                default:throw new InvalidOperationException();
            }
        }
        private void Combine(Expr left,Token op,Expr right,int depth,bool test)
        {
            Value(left,depth);
            bool add=op.Text=="+";
            string action=add?"ADD":"SUB";
            string role=test?"compare":add?"add":"subtract";
            if(right is Number literal)
            {
                Emit((test?"CMPI":action+"I")+$" 0x{literal.Value:X2}",op.At,role,Postfix.Sites(literal));
                return;
            }
            if(right is Variable variable)
            {
                Emit(action+" "+Address(variable.Name),op.At,role,variable.At);return;
            }
            // Always evaluate left before right. In particular, never reorder
            // key() reads even when the right side is a deeper expression.
            string temp=Temp(depth,op.At);
            Emit("STORE "+temp,left.At,"spill");
            Value(right,depth+1);
            if(add){Emit("ADD "+temp,op.At,role);return;}
            string rhs=Temp(depth+1,op.At);
            Emit("STORE "+rhs,right.At,"spill");
            Emit("LOAD "+temp,left.At,"reload");
            Emit("SUB "+rhs,op.At,role);
        }

        private void JumpIfFalse(Conditional branch,string end)
        {
            var lhs=Prepare(branch.Left);
            if(branch.Test is Token op)Combine(lhs,op,Prepare(branch.Right!),0,true);
            else{Value(lhs);Emit("CMPI 0",branch.Head.At,"compare");}
            void Jump(string opCode,string to)=>Emit(opCode+" "+to,branch.Head.At,"branch");
            switch(branch.Test?.Text)
            {
                case "==":Jump("JNZ",end);break;
                case "<":Jump("JC",end);break;
                case ">=":Jump("JNC",end);break;
                case ">":Jump("JNC",end);Jump("JZ",end);break;
                case "<=":
                    var pass=Label();
                    Jump("JZ",pass);Jump("JC",end);Mark(pass);break;
                default:Jump("JZ",end);break;
            }
        }

        private void Block(Statement[] body)
        {
            foreach(var statement in body)
            {
                var head=statement.Head;
                if(statement is Simple s)
                {
                    Value(Prepare(s.Value));
                    switch(head.Text)
                    {
                        case "out":Emit("OUT 0",head.At,"lamps");break;
                        case "print":Emit("OUT 1",head.At,"display");break;
                        default:Emit("STORE "+Address(head.Text),head.At,"assign");break;
                    }
                    continue;
                }
                var branch=(Conditional)statement;
                bool loop=head.Text=="while";
                string end=Label(),other=branch.Otherwise.Length==0?end:Label();
                string? start=loop?Label():null;
                if(start!=null)Mark(start);
                JumpIfFalse(branch,other);
                Block(branch.Body);
                if(start!=null)Emit("JMP "+start,head.At,"repeat");
                if(other!=end)
                {
                    Emit("JMP "+end,head.At,"skip");
                    Mark(other);Block(branch.Otherwise);
                }
                Mark(end);
            }
        }
        public ByteResult Build(string source)
        {
            Block(syntax.Body);
            Emit("HALT",syntax.End,"halt");
            var code=string.Join('\n',lines);
            var assembled=Assembler.Build(code);
            if(assembled.Image is not {} rom || rom.Words.Length!=map.Count)
                throw new CompileIssue("ASSEMBLY",syntax.End,assembled.Error?.Detail??"Assembly length mismatch.");
            var info=new ByteInfo(Target,Version,profile,source,Assembler.Hash(Encoding.ASCII.GetBytes(source)),
                syntax.Symbols,spills,[..map]);
            return new(rom,info,null);
        }
    }
}

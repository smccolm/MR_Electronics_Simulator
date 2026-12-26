namespace Workshop.Core.Bench8;

public record PortWrite(int Port,int Value);
public record ByteOutcome(string Stop,int Consumed,Dictionary<string,int> Variables,PortWrite[] Transcript);
public record ByteCheck(ByteResult Build,ByteOutcome? Expected,ByteOutcome? Actual,int Retired,
    bool? Matched,string? Difference);

// A second semantics for the language. This walks parsed statements and
// named values. It has no assembly decoder, instruction flags or spill slots.
public static class ByteVerifier
{
    private sealed class Halt(string reason):Exception(reason);
    private sealed class Evaluator(Syntax syntax,string keys)
    {
        private readonly Dictionary<string,int> values=syntax.Symbols.Keys.ToDictionary(name=>name,_=>0);
        private readonly List<PortWrite> writes=[];
        private int used,fuel=32768;
        private void Charge(){if(--fuel<0)throw new Halt("EVALUATION_LIMIT");}
        private int Evaluate(Expr x)
        {
            Charge();
            switch(x)
            {
                case Number n:return n.Value;
                case Variable v:return values[v.Name];
                case ReadKey:
                    if(used==keys.Length)throw new Halt("WAIT_KEY");
                    return keys[used++];
                case BinaryExpr b:
                    int a=Evaluate(b.Left),rhs=Evaluate(b.Right);
                    return (b.Operator.Text=="+"?a+rhs:a-rhs)&255;
                default:throw new InvalidOperationException();
            }
        }
        private bool Test(Conditional c)
        {
            int a=Evaluate(c.Left);
            if(c.Right==null)return a!=0;
            int b=Evaluate(c.Right);
            return c.Test!.Value.Text switch
            {
                "=="=>a==b,"!="=>a!=b,"<"=>a<b,"<="=>a<=b,">"=>a>b,">="=>a>=b,
                _=>throw new InvalidOperationException()
            };
        }
        private void Execute(Statement[] block)
        {
            foreach(var statement in block)
            {
                Charge();
                if(statement is Simple simple)
                {
                    int value=Evaluate(simple.Value);
                    var name=statement.Head.Text;
                    if(name is "out" or "print")
                    {
                        if(writes.Count==Computer.MaxInstructions)throw new Halt("EVALUATION_LIMIT");
                        writes.Add(new(name=="out"?0:1,value));
                    }
                    else values[name]=value;
                }
                else
                {
                    var c=(Conditional)statement;
                    if(c.Head.Text=="while"){while(Test(c))Execute(c.Body);}
                    else Execute(Test(c)?c.Body:c.Otherwise);
                }
            }
        }
        public ByteOutcome Run()
        {
            string stop="HALT";
            try{Execute(syntax.Body);}catch(Halt e){stop=e.Message;}
            return new(stop,used,values,[..writes]);
        }
    }

    public static ByteCheck Check(string source,string profile,Wiring hw,string keys="")
    {
        if(keys.Length>256 || keys.Any(ch=>ch>126 || ch<32 && ch!='\n'))throw new DomainError("KEY_LIMIT");
        var build=ByteCompiler.Compile(source,profile);
        if(build.Error!=null)return new(build,null,null,0,null,"BUILD_FAILED");
        var expected=new Evaluator(Parser.Parse(source),keys).Run();
        var board=new Blueprint(hw,build.Program!,build.Info);
        var machine=new Clock(board,keys);
        var actual=machine.ExecuteProgram(build.Info!);
        string? difference=null;
        if(actual.Stop=="DIVERGED")difference="HARDWARE";
        else if(actual.Stop=="TRACE_LIMIT" || expected.Stop=="EVALUATION_LIMIT")
            return new(build,expected,actual,machine.Edge/4,null,"LIMIT");
        else if(actual.Stop!=expected.Stop)difference="STOP";
        else if(actual.Consumed!=expected.Consumed)difference="INPUT";
        else if(!actual.Transcript.SequenceEqual(expected.Transcript))difference="OUTPUT";
        else if(expected.Variables.Any(kv=>actual.Variables[kv.Key]!=kv.Value))difference="VARIABLES";
        return new(build,expected,actual,machine.Edge/4,difference==null,difference);
    }
}

using System.Globalization;

namespace Workshop.Core.Bench8;

// All user-facing locations are one-based. The scanner accepts ASCII so
// editor columns, byte columns and UTF-16 offsets agree on a source line.
public readonly record struct Site(int Line,int Column,int Length)
{
    public bool Contains(int line,int column)=>Line==line && Column<=column && column<Column+Length;
}

internal sealed class CompileIssue(string code,Site site,string detail) : Exception(detail)
{
    public Diagnostic Error {get;}=new(code,site.Line,detail,site.Column,site.Length);
}

internal readonly record struct Token(string Text,Site At);
internal abstract record Expr(Site At);
internal sealed record Number(Site At,int Value,Site[]? Folded=null):Expr(At);
internal sealed record Variable(Site At,string Name):Expr(At);
internal sealed record ReadKey(Site At):Expr(At);
internal sealed record BinaryExpr(Token Operator,Expr Left,Expr Right):Expr(Operator.At)
{
    public int Height {get;}=1+Math.Max((Left as BinaryExpr)?.Height??0,(Right as BinaryExpr)?.Height??0);
}
internal abstract record Statement(Token Head);
internal sealed record Simple(Token Head,Expr Value):Statement(Head);
internal sealed record Conditional(Token Head,Expr Left,Token? Test,Expr? Right,
    Statement[] Body,Statement[] Otherwise):Statement(Head);
internal sealed record Syntax(Statement[] Body,Dictionary<string,int> Symbols,Site End);

internal sealed class Parser
{
    private const int MaxTokens=2048,MaxDepth=32;
    private readonly List<Token> tokens=[];
    private readonly Dictionary<string,int> symbols=new(StringComparer.Ordinal);
    private HashSet<string> known=new(StringComparer.Ordinal);
    private int index;
    private Token Here=>tokens[index];
    private Token Take()=>tokens[index++];
    private bool Is(string text)=>Here.Text==text;

    private void Scan(string source)
    {
        if(source.Length>Assembler.MaxChars)throw new CompileIssue("SOURCE_LIMIT",new(1,1,1),"Use at most 8192 characters.");
        int line=1,start=0;
        void Put(string text,int offset,int length)
        {
            var at=new Site(line,offset-start+1,length);
            if(tokens.Count>=MaxTokens)throw new CompileIssue("TOKEN_LIMIT",at,"Program exceeds 2048 tokens.");
            tokens.Add(new(text,at));
        }
        bool comment=false;
        for(int i=0;i<source.Length;)
        {
            char c=source[i];
            if(c=='\n')
            {
                Put(";",i,1);comment=false;start=++i;
                if(++line>512)throw new CompileIssue("SOURCE_LIMIT",new(line,1,1),"Use at most 512 lines.");
                continue;
            }
            if(c is '\t' or '\r' or ' '){i++;continue;}
            if(c is <' ' or >'~')throw new CompileIssue("SOURCE_CHARACTER",new(line,i-start+1,1),"Use ASCII text.");
            if(comment || c=='#' || c=='/' && i+1<source.Length && source[i+1]=='/')
            {comment=true;i++;continue;}
            int begin=i++;
            if(char.IsAsciiLetterOrDigit(c) || c=='_')
                while(i<source.Length && (char.IsAsciiLetterOrDigit(source[i]) || source[i]=='_'))i++;
            else if(c is '=' or '!' or '<' or '>')
            {
                if(i<source.Length && source[i]=='=')i++;
            }
            else if(!"{}();+-".Contains(c))
                throw new CompileIssue("TOKEN",new(line,begin-start+1,1),$"Unexpected '{c}'.");
            Put(source[begin..i],begin,i-begin);
        }
        tokens.Add(new("",new(line,source.Length-start+1,1)));
    }

    private static bool Identifier(string word)=>word.Length>0 && (char.IsAsciiLetter(word[0])||word[0]=='_')
        && word is not ("out" or "print" or "key" or "if" or "else" or "while");
    private void Expect(string token)
    {
        if(!Is(token))throw new CompileIssue("EXPECTED",Here.At,$"Expected '{token}'.");
        Take();
    }
    private void Breaks(){while(Is(";"))Take();}
    private void Limit(int depth)
    {
        if(depth>MaxDepth)throw new CompileIssue("DEPTH",Here.At,"Simplify nested expressions or blocks.");
    }

    private Expr Atom(int depth)
    {
        Limit(depth);
        var t=Here;
        if(Is("(")){Take();var value=Expression(depth+1);Expect(")");return value;}
        if(Is("key")){Take();Expect("(");Expect(")");return new ReadKey(t.At);}
        if(Identifier(t.Text))
        {
            if(!known.Contains(t.Text))throw new CompileIssue("UNKNOWN_VARIABLE",t.At,"Assign "+t.Text+" first.");
            Take();return new Variable(t.At,t.Text);
        }
        if(t.Text.Length==0 || !char.IsAsciiDigit(t.Text[0]))
            throw new CompileIssue("EXPRESSION",t.At,"Expected a byte, name, key() or '('.");
        bool hex=t.Text.StartsWith("0x",StringComparison.OrdinalIgnoreCase);
        if(!byte.TryParse(hex?t.Text[2..]:t.Text,hex?NumberStyles.AllowHexSpecifier:NumberStyles.None,
            CultureInfo.InvariantCulture,out byte n))
            throw new CompileIssue("BYTE_RANGE",t.At,"Use a byte from 0 to 255.");
        Take();return new Number(t.At,n);
    }
    private Expr Expression(int depth=0)
    {
        var left=Atom(depth);
        int terms=0;
        while(Is("+") || Is("-"))
        {
            if(++terms>64)throw new CompileIssue("TERM_LIMIT",Here.At,"Split this expression into assignments.");
            var op=Take();
            left=new BinaryExpr(op,left,Atom(depth));
            if(left is BinaryExpr {Height:>64})throw new CompileIssue("DEPTH",op.At,"Use an intermediate variable.");
        }
        return left;
    }
    private Conditional Branch(int depth)
    {
        var head=Take();
        var left=Expression();
        Token? test=null;Expr? right=null;
        if(Here.Text is "==" or "!=" or "<" or "<=" or ">" or ">=")
        {test=Take();right=Expression();}
        Breaks();Expect("{");
        var incoming=new HashSet<string>(known,StringComparer.Ordinal);
        var body=Sequence(depth+1);Expect("}");
        var after=known;known=incoming;
        Statement[] otherwise=[];
        if(head.Text=="if")
        {
            int save=index;Breaks();
            if(Is("else"))
            {
                Take();Breaks();Expect("{");otherwise=Sequence(depth+1);Expect("}");
                known.IntersectWith(after);
            }
            else index=save;
        }
        return new(head,left,test,right,body,otherwise);
    }
    private Statement ParseStatement(int depth)
    {
        var head=Here;
        if(Is("if") || Is("while"))return Branch(depth);
        if(Is("out") || Is("print"))
        {
            Take();Expect("(");var arg=Expression();Expect(")");
            return new Simple(head,arg);
        }
        if(!Identifier(head.Text))throw new CompileIssue("STATEMENT",head.At,"Expected assignment, out, print, if or while.");
        if(head.Text.Length>16)throw new CompileIssue("NAME_LIMIT",head.At,"Names use up to 16 characters.");
        Take();Expect("=");
        var value=Expression();
        if(!symbols.ContainsKey(head.Text))
        {
            if(symbols.Count>=ByteCompiler.VariableCount)
                throw new CompileIssue("RAM_FULL",head.At,"Variable space is full (00–BF).");
            symbols.Add(head.Text,symbols.Count);
        }
        known.Add(head.Text);
        return new Simple(head,value);
    }
    private Statement[] Sequence(int depth)
    {
        Limit(depth);Breaks();
        var list=new List<Statement>();
        while(!Is("") && !Is("}"))
        {
            list.Add(ParseStatement(depth));
            if(!Is("") && !Is("}") && !Is(";"))throw new CompileIssue("SEPARATOR",Here.At,"Start a new statement on a new line.");
            Breaks();
        }
        return [..list];
    }
    public static Syntax Parse(string source)
    {
        var parser=new Parser();
        parser.Scan(source);
        var body=parser.Sequence(0);
        if(!parser.Is(""))throw new CompileIssue("BRACE",parser.Here.At,"Unexpected '}'.");
        if(body.Length==0)throw new CompileIssue("EMPTY_PROGRAM",parser.Here.At,"Enter a program.");
        return new(body,parser.symbols,parser.Here.At);
    }
}

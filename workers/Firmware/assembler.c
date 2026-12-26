// Fixed-memory two-pass assembler for the workshop's RV32 lesson subset.
// Freestanding wasm32. Only the input/output buffers and assemble are exported.
typedef unsigned U;
_Static_assert(sizeof(U)==4, "Requires 32 bit words");
enum { MAX_WORDS=1024, MAX_NAMES=192, MAX_SOURCE=16384, WIDTH=48 };
static char source[MAX_SOURCE+1];
static struct { U error,line,column,count,words[MAX_WORDS],rows[MAX_WORDS]; } output;
static char names[MAX_NAMES][WIDTH];
static U labels[MAX_NAMES],nameCount,pos,line,begin,pass,tokenStart;
static char token[WIDTH];
static int size;
static const U base=0x20010000;

__attribute__((export_name("input"))) char *input(void){return source;}
__attribute__((export_name("output"))) void *result(void){return (void*)&output;}

static void fail(U code){
    if(!output.error){
        output.error=code;
        output.line=line;
        output.column=(size?tokenStart:pos)-begin+1;
    }
}
static int alpha(char c){return (c>='a'&&c<='z')||(c>='A'&&c<='Z')||c=='_';}
static int digit(char c){return c>='0'&&c<='9';}
static int same(const char *a,const char *b){
    while(*a && *a==*b){a++;b++;}
    return *a==*b;
}
static void space(void){
    while(source[pos]==' '||source[pos]=='\t'||source[pos]=='\r')pos++;
}
static int atEnd(void){space();return !source[pos]||source[pos]=='\n'||source[pos]=='#';}
static int accept(char c){
    space();
    if(source[pos]!=c)return 0;
    pos++;return 1;
}
static void expect(char c){if(!accept(c)){size=0;fail(1);}}
static void scan(void){
    space();tokenStart=pos;size=0;
    while(alpha(source[pos])||digit(source[pos])||source[pos]=='.'){
        if(size>=WIDTH-1){fail(2);break;}
        token[size++]=source[pos++];
    }
    token[size]=0;
    if(!size)fail(3);
}
static int is(const char *s){return same(token,s);}
static U regno(void){
    scan();
    if(is("zero"))return 0;
    if(is("ra"))return 1;
    if(is("sp"))return 2;
    if(is("t0"))return 5;
    if(is("t1"))return 6;
    if(is("t2"))return 7;
    if(is("a0"))return 10;
    if(is("a1"))return 11;
    if(token[0]=='x' && size>=2 && size<=3 && digit(token[1]) && (size==2||digit(token[2]))){
        U r=token[1]-'0';
        if(size==3)r=r*10+(token[2]-'0');
        if(r<32)return r;
    }
    fail(4);return 0;
}
static U number(void){
    int neg=accept('-');scan();
    U v=0,b=10,i=0;
    if(size>2&&token[0]=='0'&&(token[1]=='x'||token[1]=='X')){i=2;b=16;}
    for(;i<(U)size;i++){
        char c=token[i];
        U d=digit(c)?(U)(c-'0'):c>='a'&&c<='f'?(U)(c-'a'+10):c>='A'&&c<='F'?(U)(c-'A'+10):16;
        if(d>=b || v>(0xffffffffu-d)/b){fail(5);return 0;}
        v=v*b+d;
    }
    if(neg&&v>0x80000000u)fail(5);
    return neg?0u-v:v;
}
static U signedField(U bits){
    U v=number();
    U half=1u<<(bits-1);
    if(v+half>=2*half)fail(6);
    return v&(2*half-1);
}
static U target(void){
    scan();
    if(!pass)return output.count*4;
    for(U i=0;i<nameCount;i++)if(is(names[i]))return labels[i];
    fail(7);return 0;
}
static void emit(U word){
    if(output.count>=MAX_WORDS){fail(8);return;}
    output.words[output.count]=word;
    output.rows[output.count++]=line;
}
static void instruction(void){
    U rd,rs,v,fun;
    if(is("nop")){emit(0x13);return;}
    if(is("ebreak")){emit(0x00100073);return;}
    if(is("mret")){emit(0x30200073);return;}
    if(is("ret")){emit(0x8067);return;}
    if(is("li")||is("la")){
        int address=is("la");
        rd=regno();expect(',');
        v=address?base+target():number();
        emit(((v+0x800u)&0xfffff000u)|(rd<<7)|0x37);
        emit((v<<20)|(rd<<15)|(rd<<7)|0x13);
        return;
    }
    if(is("lui")||is("auipc")){
        U op=is("lui")?0x37:0x17;
        rd=regno();expect(',');v=number();
        if(v>0xfffff)fail(6);
        emit((v<<12)|(rd<<7)|op);return;
    }
    if(is("j")||is("jal")||is("call")){
        int explicitRd=is("jal");rd=is("j")?0:1;
        if(explicitRd){rd=regno();expect(',');}
        v=target()-4*output.count;
        emit(((v&0x100000)<<11)|((v&0x7fe)<<20)|((v&0x800)<<9)|(v&0xff000)|(rd<<7)|0x6f);
        return;
    }
    if(is("beq")||is("bne")||is("blt")||is("bge")||is("bltu")||is("bgeu")){
        fun=is("beq")?0:is("bne")?1:is("blt")?4:is("bge")?5:is("bltu")?6:7;
        rs=regno();expect(',');U rt=regno();expect(',');
        v=target()-4*output.count;
        if(v+4096>=8192)fail(6);
        emit(((v&0x1000)<<19)|((v&0x7e0)<<20)|(rt<<20)|(rs<<15)|(fun<<12)|((v&30)<<7)|((v&0x800)>>4)|0x63);
        return;
    }
    if(is("lw")||is("sw")||is("lb")||is("lbu")||is("sb")||is("jalr")){
        int store=is("sw")||is("sb"),jump=is("jalr");
        fun=(is("lw")||is("sw"))?2:is("lbu")?4:0;
        rd=regno();expect(',');v=signedField(12);expect('(');rs=regno();expect(')');
        U common=(rs<<15)|(fun<<12);
        if(store)emit(((v&0xfe0)<<20)|(rd<<20)|common|((v&31)<<7)|0x23);
        else emit((v<<20)|common|(rd<<7)|(jump?0x67:3));
        return;
    }
    if(is("csrw")||is("csrs")||is("csrc")||is("csrr")){
        int read=is("csrr");fun=is("csrw")?1:is("csrc")?3:2;
        rd=0;rs=0;
        if(read){rd=regno();expect(',');}
        scan();
        v=is("mtvec")?0x305:is("mstatus")?0x300:is("mie")?0x304:is("mepc")?0x341:is("mcause")?0x342:0;
        if(!v)fail(9);
        if(!read){expect(',');rs=regno();}
        emit((v<<20)|(rs<<15)|(fun<<12)|(rd<<7)|0x73);return;
    }
    static const char *const imm[]={"addi","slli","slti","sltiu","xori","srli","ori","andi"};
    static const char *const alu[]={"add","sll","slt","sltu","xor","srl","or","and"};
    for(fun=0;fun<8;fun++){
        int sub=fun==0&&is("sub"),shr=fun==5&&(is("sra")||is("srai"));
        int literal=is(imm[fun])||(fun==5&&is("srai"));
        if(!literal&&!is(alu[fun])&&!sub&&!shr)continue;
        rd=regno();expect(',');rs=regno();expect(',');
        if(literal && (fun==1||fun==5)){v=number();if(v>31)fail(6);}
        else v=literal?signedField(12):regno();
        emit(((sub||shr)?0x40000000u:0)|(v<<20)|(rs<<15)|(fun<<12)|(rd<<7)|(literal?0x13:0x33));
        return;
    }
    fail(10);
}
static void row(void){
    if(atEnd())return;
    scan();
    if(accept(':')){
        if(!alpha(token[0]))fail(11);
        if(!pass){
            if(nameCount>=MAX_NAMES){fail(12);return;}
            for(U i=0;i<nameCount;i++)if(is(names[i])){fail(11);return;}
            for(int i=0;i<=size;i++)names[nameCount][i]=token[i];
            labels[nameCount++]=output.count*4;
        }
        if(atEnd())return;
        scan();
    }
    if(!output.error)instruction();
    if(!atEnd()){size=0;fail(13);}
}
__attribute__((export_name("assemble"))) void assemble(U n){
    output.error=0;nameCount=0;
    if(n>MAX_SOURCE){output.error=14;return;}
    source[n]=0;
    for(pass=0;pass<2;pass++){
        pos=0;line=1;output.count=0;
        while(pos<n){
            begin=pos;row();
            if(output.error)return;
            while(pos<n&&source[pos]!='\n')pos++;
            if(pos<n)pos++;
            line++;
        }
    }
    if(!output.count){output.line=1;output.column=1;output.error=15;}
}

"""Independent checks on the four fixed project lessons, never on external inputs."""
from pathlib import Path
import subprocess, os, json, base64, re, tempfile

root=Path(os.environ["RUNNER_TEMP"])
renode=root/"renode"/"renode"
work=Path(tempfile.mkdtemp(dir=root))
cli=["dotnet","src/Cli/bin/Debug/net10.0/Cli.dll"]
lab=work/"probe.mrlab"
def query(tool,**request):
    proc=subprocess.run([*cli,tool,lab],input=json.dumps(request),text=True,capture_output=True,timeout=20)
    assert proc.returncode==0,(proc.stdout[:600],proc.stderr[:600])
    return json.loads(proc.stdout)
view=query("project",operation="create")
first=dict(operation="preview",projectId=view["projectId"],revision=0)
def demo(name):
    commands=[dict(action="example",name=name),dict(action="build"),dict(action="run",count=128)]
    return query("firmware",**first,commands=commands)["result"]

def gnu(name,image):
    src=image["source"]
    lines=src["main"]+"\n"+src["io"]+"\n"
    # Our call uses a single JAL. Our la always uses the absolute pair.
    lines=re.sub(r"\bcall\s+(\w+)",r"jal x1, \1",lines)
    lines=re.sub(r"\bla\s+(\w+),\s*(\w+)",r"lui \1, %hi(\2)\naddi \1,\1,%lo(\2)",lines)
    (work/"source.s").write_text(lines)
    def rv(cmd,*args):
        subprocess.run(["riscv64-unknown-elf-"+cmd,*args],check=True,cwd=work,timeout=10)
    rv("as","-march=rv32i_zicsr","-mabi=ilp32","-mno-relax","-o","ref.o","source.s")
    rv("ld","-m","elf32lriscv","--no-relax","-Ttext=0x20010000","-e","0x20010000","-o","ref.elf","ref.o")
    rv("objcopy","-O","binary","ref.elf","ref.bin")
    expected=(work/"ref.bin").read_bytes()
    binary=base64.b64decode(image["code"])
    assert expected==binary,(name,expected.hex(),binary.hex())
    print("GNU_RV32_MATCH",name,len(binary),image["hash"])
    path=work/(name+".bin")
    path.write_bytes(binary)
    return path

# Check every remaining instruction family, including the arithmetic right
# shift lane. This fixture is assembled only, never run on the host.
isa="""
start:
    lui x1, 0x80000
    auipc x2, 2
    add x3, x4, x5
    sub x4, x5, x6
    sll x5, x6, x7
    srl x6, x7, x8
    sra x7, x8, x9
    slt x8, x9, x10
    sltu x9, x10, x11
    xor x10, x11, x12
    or x11, x12, x13
    and x12, x13, x14
    addi x13, x14, -2048
    slli x14, x15, 31
    srli x15, x16, 16
    srai x16, x17, 1
    slti x17, x18, -1
    sltiu x18, x19, -1
    ori x19, x20, 123
    xori x20, x21, 0x101
    andi x21, x22, 0x4ee
    sw x22, -4(x23)
    sb x23, 2047(x24)
    lw x24, -8(x25)
    lb x25, 9(x26)
    lbu x26, 11(x27)
    beq x27,x28,start
    bne x28,x29,end
    blt x29,x30,start
    bge x30,x31,end
    bltu x31,x0,start
    bgeu x0,x1,end
    jal x1,start
    jalr x2, -12(x3)
    j end
    csrw mepc, x1
    csrr x2, mcause
    csrs mie, x3
    csrc mstatus, x4
    mret
end:
    nop
    ebreak
"""
fixture=query("firmware",**first,commands=[dict(action="build",files=dict(main=isa))])
gnu("Instructions",fixture["result"]["page"]["active"])

def emulate(name,path):
    script=work/(name+".resc")
    tx=work/"uart.txt"
    cmds=["mach create","machine LoadPlatformDescription @"+str(root/"fe310.repl"),
          "sysbus LoadBinary @"+str(path)+" 0x20010000","cpu PC 0x20010000","logLevel 3 gpioInputs"]
    advance='emulation RunFor "0.0001"'
    port="sysbus ReadDoubleWord 0x1001200c"
    if name=="Blink":
        cmds+=["cpu Step 3",port,"cpu Step 1",port,"cpu Step 16",port]
    if name=="Button":
        cmds+=["cpu Step 10",port,"gpioInputs OnGPIO 2 true","sysbus ReadDoubleWord 0x10012000",
               "cpu Step 4",port,"gpioInputs OnGPIO 2 false","cpu Step 5",port]
    if name=="Timer":
        cmds+=[advance,port,"cpu GetRegister 10"]
    if name=="ButtonHarness":
        # In 1.17.1 OnGPIO requires output enable. Stage each external level
        # while the CPU is stopped and restore direction before guest execution.
        def inject(value):
            return ["sysbus WriteDoubleWord 0x10012008 0x80004","gpioInputs OnGPIO 2 "+value,
                    "sysbus WriteDoubleWord 0x10012008 0x80000"]
        cmds+=["cpu Step 10",port,*inject("true"),"sysbus ReadDoubleWord 0x10012000",
               "cpu Step 4",port,*inject("false"),"cpu Step 5",port]
    if name=="Serial":
        cmds+=["uart0 CreateFileBackend @"+str(tx),advance,"uart0 WriteChar 65",advance,
               "sysbus ReadDoubleWord 0x80000000"]
    script.write_text("\n".join(cmds)+"\n")
    run=subprocess.run([renode,"--disable-xwt","--console","--plain","-e","include @"+str(script)+"; quit"],
                       capture_output=True,text=True,timeout=35,cwd=renode.parent)
    log=run.stdout+run.stderr
    values=[int(x,16) for x in re.findall(r"^0x([0-9A-Fa-f]{8})\s*$",log,re.M)]
    print("RENODE_TEST",name,values)
    assert run.returncode==0 and "[ERROR]" not in log,log[-2000:]
    if name=="Serial": assert tx.read_bytes()==b"A"
    return values,log

for name in ["Blink","Button","Timer","Serial"]:
    result=demo(name)
    binary=gnu(name,result["page"]["active"])
    values,log=emulate(name,binary)
    current=result["capture"]["current"]
    if name=="Blink":
        levels=[e["value"]<<19 for e in result["capture"]["events"] if e["signal"]=="GPIO19"]
        assert values==levels[:3]==[0,524288,0],log[-1800:]
    if name=="Timer":
        assert values==[current["registers"]["output"],current["x"][10]]==[524288,0x80000007],log[-1800:]
    if name=="Serial":
        assert values==[current["x"][8]]==[65] and current["serial"]=="A",log[-1800:]
    if name=="Button":
        commands=[dict(action="example",name=name),dict(action="build"),dict(action="button",tick=10,enabled=True),
                  dict(action="button",tick=14,enabled=False),dict(action="run",count=19)]
        button=query("firmware",**first,commands=commands)["result"]["capture"]
        levels=[e["value"]<<19 for e in button["events"] if e["signal"]=="GPIO19"]
        assert levels==[0,524288,0,524288]
        assert values==[524288,0,524288,524288],log[-2500:]
        print("RENODE_1_17_1_INPUT_ONLY_LIMIT",values)
        staged,log=emulate("ButtonHarness",binary)
        assert staged==[levels[1],4,levels[2],levels[3]],log[-2500:]
print("RENODE_BEHAVIOR_OK")
# The HDL design is a trusted repository fixture. Only fixed binary vectors
# are exchanged with it. Incoming source text never reaches a host compiler.
assert button["truncated"] is False
signals={"GPIO19":1,"GPIO2":0,"LED":0,"GPIO3":1}
vectors=[]
for tick in range(20):
    for event in button["events"]:
        if event["tick"]==tick and event["signal"] in signals: signals[event["signal"]]=event["value"]
    vectors.append("".join(str(n) for n in signals.values()))
(work/"pins.mem").write_text("\n".join(vectors)+"\n")
hdl=Path("fixtures/firmware/harness.sv").resolve()
subprocess.run(["verilator","--binary","--timing","-j","2","--top-module","harness",hdl],
               timeout=90,check=True,cwd=work)
subprocess.run([work/"obj_dir/Vharness"],timeout=10,check=True,cwd=work)

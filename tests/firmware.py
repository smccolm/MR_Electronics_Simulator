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

def emulate(name,path):
    script=work/(name+".resc")
    tx=work/"uart.txt"
    cmds=["mach create","machine LoadPlatformDescription @"+str(root/"fe310.repl"),
          "sysbus LoadBinary @"+str(path)+" 0x20010000","cpu PC 0x20010000"]
    advance='emulation RunFor "0.0001"'
    port="sysbus ReadDoubleWord 0x1001200c"
    if name=="Blink":
        cmds+=["cpu Step 3",port,"cpu Step 1",port,"cpu Step 16",port]
    if name=="Button":
        cmds+=[advance,port,"gpioInputs OnGPIO 2 true",advance,port]
    if name=="Timer":
        cmds+=[advance,port,"cpu GetRegister 10"]
    if name=="Serial":
        cmds+=["uart0 CreateFileBackend @"+str(tx),advance,"uart0 WriteChar 65",advance,
               "sysbus ReadDoubleWord 0x80000000"]
    script.write_text("\n".join(cmds)+"\n")
    run=subprocess.run([renode,"--disable-xwt","--console","--plain","-e","include @"+str(script)+"; quit"],
                       capture_output=True,text=True,timeout=35,cwd=renode.parent)
    log=run.stdout+run.stderr
    print("RENODE_TEST",name,log[-1450:])
    if tx.exists():print("UART_DATA",tx.read_bytes()[:10])
    return log

for name in ["Blink","Button","Timer","Serial"]:
    result=demo(name)
    binary=gnu(name,result["page"]["active"])
    emulate(name,binary)

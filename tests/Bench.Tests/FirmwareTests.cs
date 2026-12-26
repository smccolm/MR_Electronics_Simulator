using Workshop.Firmware;
using Xunit;

namespace Workshop.Tests;

public sealed class FirmwareTests
{
    [Fact]
    public void CompileAllLessonsInARestrictedStore()
    {
        foreach(var name in Lessons.Names)
        {
            var source=Lessons.Example(name);
            var result=Assembler.Build(source);
            Assert.True(result.Image!=null,result.Error?.ToString());
            Assert.Equal("c554a5b419e9328ef847c7ba369af4179ea782600851c80698a66b704d0f3b40",result.Tool.WorkerHash);
            Assert.Equal(result.Image.Hash,Assembler.Build(source).Image!.Hash);
            Assert.Equal(result.Image.Code.Length/4,result.Image.Map.Length);
        }
        var bad=Assembler.Build(new("call missing"));
        Assert.Equal("ASM07",bad.Error!.Code);
        Assert.Equal("io.s",Assembler.Build(new("nop",".include bad")).Error!.At.File);
        Assert.Throws<FirmwareError>(()=>Assembler.Build(new(new string('a',20000))));
    }
}

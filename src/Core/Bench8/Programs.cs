namespace Workshop.Core.Bench8;

public static class Programs
{
    public static readonly string[] Names=["Carry","Monitor","Landing"];
    public static string Get(string? name)=>name switch
    {
        "Carry"=>"""
            LOADI 0x0F
            ADDI  0x01
            OUT   0x00
            HALT
            """,
        "Monitor"=>"""
            ; W + byte writes RAM[X]. P reads.
            ; > and < move X. ? shows help.
            start: LOADI 12
                   OUT 1
                   LOADI 62
                   OUT 1
            read:  IN 1
                   CMPI 87
                   JZ write
                   CMPI 80
                   JZ peek
                   CMPI 62
                   JZ next
                   CMPI 60
                   JZ prev
                   CMPI 63
                   JZ help
                   CMPI 67
                   JZ start
                   JMP read
            write: IN 1
                   STOREX
            peek:  LOADX
                   OUT 0
                   OUT 1
                   JMP read
            next:  INCX
                   JMP addr
            prev:  DECX
            addr:  TXA
                   OUT 0
                   JMP read
            help:  LOADI 10
                   OUT 1
                   LOADI 87
                   OUT 1
                   LOADI 80
                   OUT 1
                   LOADI 60
                   OUT 1
                   LOADI 62
                   OUT 1
                   LOADI 67
                   OUT 1
                   LOADI 10
                   OUT 1
                   JMP read
            """,
        "Landing"=>"""
            ; Dock the light on LED 4.
            ; A left, D right, R restart
            boot: LOADI 12
                  OUT 1
                  LOADI 52
                  OUT 1
                  LOADI 1
            move: OUT 0
                  STORE 0
                  CMPI 16
                  JZ dock
            key:  IN 1
                  CMPI 82
                  JZ boot
                  CMPI 65
                  JZ left
                  CMPI 68
                  JNZ key
                  LOAD 0
                  SHR
                  JZ lost
                  JMP move
            left: LOAD 0
                  SHL
                  JZ lost
                  JMP move
            dock: LOADI 43
                  JMP end
            lost: LOADI 0
                  OUT 0
                  LOADI 45
            end:  OUT 1
            wait: IN 1
                  CMPI 82
                  JNZ wait
                  JMP boot
            """,
        _=>throw new DomainError("COMPUTER_EXAMPLE")
    };
}

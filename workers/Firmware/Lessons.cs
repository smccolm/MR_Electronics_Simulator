namespace Workshop.Firmware;

public static class Lessons
{
    public static readonly string[] Names=["Blink","Button","Timer","Serial"];
    public static SourceFiles Example(string name)=>name switch
    {
        "Blink"=>new("""
            # Green LED on GPIO19 (active low)
            lui  x5, 0x10012
            lui  x6, 0x80
            sw   x6, 8(x5)
            blink:
              sw   x6, 12(x5)
              call wait
              sw   x0, 12(x5)
              call wait
              j blink
            ""","""
            # Six iterations between transitions
            wait:
              addi x7, x0, 6
            delay:
              addi x7, x7, -1
              bne  x7, x0, delay
              ret
            """),
        "Button"=>new("""
            # GPIO2 high turns the LED on
            lui  x5, 0x10012
            lui  x6, 0x80
            addi x7, x0, 12
            sw   x7, 4(x5)
            sw   x6, 8(x5)
            poll:
              lw   x8, 0(x5)
              andi x9, x8, 4
              bne  x9, x0, on
              sw   x6, 12(x5)
              j poll
            on:
              sw   x0, 12(x5)
              j poll
            """),
        "Timer"=>new("""
            # Compare mtime against two ticks
            lui  x5, 0x10012
            lui  x6, 0x80
            sw   x6, 8(x5)
            lui  x7, 0x2004
            la   x8, alarm
            csrw mtvec, x8
            addi x8, x0, 2
            sw   x8, 0(x7)
            sw   x0, 4(x7)
            addi x8, x0, 128
            csrs mie, x8
            addi x8, x0, 8
            csrs mstatus, x8
            idle:
              j idle
            ""","""
            # Record the cause, clear the IRQ
            alarm:
              csrr x10, mcause
              sw   x6, 12(x5)
              addi x9, x0, -1
              sw   x9, 4(x7)
              mret
            """),
        "Serial"=>new("""
            # UART0 TX to RX, result in DTIM
            lui  x5, 0x10013
            addi x6, x0, 1
            sw   x6, 8(x5)
            sw   x6, 12(x5)
            addi x7, x0, 65
            sw   x7, 0(x5)
            poll:
              lw  x8, 4(x5)
              blt x8, x0, poll
              lui x9, 0x80000
              sb  x8, 0(x9)
            done:
              j done
            """),
        _=>throw new FirmwareError("UNKNOWN_EXAMPLE")
    };
}

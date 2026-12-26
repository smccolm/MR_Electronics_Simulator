JMP boot                 ; 00  0D1A
JMP readKey              ; 01  0D09
JMP putChar              ; 02  0D0B
JMP clear                ; 03  0D0D
JMP lamps                ; 04  0D10
JMP prompt               ; 05  0D25
JMP ready                ; 06  0D12
JMP publish              ; 07  0D14
JMP newline              ; 08  0D17
readKey: IN 1            ; 09  1101
RET                      ; 0A  1C00
putChar: OUT 1           ; 0B  0301
RET                      ; 0C  1C00
clear: LOADI 12          ; 0D  010C
OUT 1                    ; 0E  0301
RET                      ; 0F  1C00
lamps: OUT 0             ; 10  0300
RET                      ; 11  1C00
ready: IN 2              ; 12  1102
RET                      ; 13  1C00
publish: CALL 4          ; 14  1B04
CALL 2                   ; 15  1B02
RET                      ; 16  1C00
newline: LOADI 10        ; 17  010A
CALL 2                   ; 18  1B02
RET                      ; 19  1C00
boot: CALL 3             ; 1A  1B03
LOADI 66                 ; 1B  0142
CALL 2                   ; 1C  1B02
LOADI 56                 ; 1D  0138
CALL 2                   ; 1E  1B02
LOADI 47                 ; 1F  012F
CALL 2                   ; 20  1B02
LOADI 79                 ; 21  014F
CALL 2                   ; 22  1B02
LOADI 83                 ; 23  0153
CALL 2                   ; 24  1B02
prompt: CALL 8           ; 25  1B08
LOADI 62                 ; 26  013E
CALL 2                   ; 27  1B02
CALL 6                   ; 28  1B06
STORE 0xE1               ; 29  06E1
CALL 1                   ; 2A  1B01
dispatch: CMPI 69        ; 2B  1D45
JZ echo                  ; 2C  0E3A
CMPI 77                  ; 2D  1D4D
JZ monitor               ; 2E  0E3E
CMPI 76                  ; 2F  1D4C
JZ landing               ; 30  0E60
CMPI 66                  ; 31  1D42
JZ client                ; 32  0E82
CMPI 79                  ; 33  1D4F
JZ overflow              ; 34  0E80
CMPI 85                  ; 35  1D55
JZ underflow             ; 36  0E81
LOADI 63                 ; 37  013F
CALL 2                   ; 38  1B02
JMP 5                    ; 39  0D05
echo: CALL 1             ; 3A  1B01
STORE 0xE0               ; 3B  06E0
CALL 7                   ; 3C  1B07
JMP 5                    ; 3D  0D05
monitor: LDXI 0          ; 3E  1400
monKey: CALL 1           ; 3F  1B01
CMPI 62                  ; 40  1D3E
JZ advance               ; 41  0E53
CMPI 81                  ; 42  1D51
JZ quit                  ; 43  0E5F
CMPI 87                  ; 44  1D57
JZ write                 ; 45  0E4E
CMPI 80                  ; 46  1D50
JZ peek                  ; 47  0E50
CMPI 60                  ; 48  1D3C
JZ back                  ; 49  0E58
CMPI 67                  ; 4A  1D43
JNZ monKey               ; 4B  0F3F
CALL 3                   ; 4C  1B03
JMP monKey               ; 4D  0D3F
write: CALL 1            ; 4E  1B01
STOREX                   ; 4F  1A00
peek: LOADX              ; 50  1900
CALL 7                   ; 51  1B07
JMP monKey               ; 52  0D3F
advance: TXA             ; 53  1600
CMPI 191                 ; 54  1DBF
JZ addr                  ; 55  0E5C
INCX                     ; 56  1700
JMP addr                 ; 57  0D5C
back: TXA                ; 58  1600
CMPI 0                   ; 59  1D00
JZ addr                  ; 5A  0E5C
DECX                     ; 5B  1800
addr: TXA                ; 5C  1600
CALL 4                   ; 5D  1B04
JMP monKey               ; 5E  0D3F
quit: JMP 5              ; 5F  0D05
landing: CALL 3          ; 60  1B03
LOADI 52                 ; 61  0134
CALL 2                   ; 62  1B02
LOADI 1                  ; 63  0101
move: CALL 4             ; 64  1B04
STORE 0xE2               ; 65  06E2
CMPI 16                  ; 66  1D10
JZ dock                  ; 67  0E79
landKey: CALL 1          ; 68  1B01
CMPI 81                  ; 69  1D51
JZ quit                  ; 6A  0E5F
CMPI 82                  ; 6B  1D52
JZ landing               ; 6C  0E60
CMPI 65                  ; 6D  1D41
JZ left                  ; 6E  0E75
CMPI 68                  ; 6F  1D44
JNZ landKey              ; 70  0F68
LOAD 0xE2                ; 71  05E2
SHR                      ; 72  0C00
JZ lost                  ; 73  0E7B
JMP move                 ; 74  0D64
left: LOAD 0xE2          ; 75  05E2
SHL                      ; 76  0B00
JZ lost                  ; 77  0E7B
JMP move                 ; 78  0D64
dock: LOADI 43           ; 79  012B
JMP score                ; 7A  0D7E
lost: LOADI 0            ; 7B  0100
CALL 4                   ; 7C  1B04
LOADI 45                 ; 7D  012D
score: CALL 2            ; 7E  1B02
JMP 5                    ; 7F  0D05
overflow: CALL overflow  ; 80  1B80
underflow: RET           ; 81  1C00
client:
LOADI 0x00               ; 82  0100
STORE 0x00 ; n           ; 83  0600
B1:
LOAD 0x00 ; n            ; 84  0500
CMPI 0x08                ; 85  1D08
JC B0                    ; 86  1090
LOAD 0x00 ; n            ; 87  0500
CALL 4                   ; 88  1B04
LOADI 0x30               ; 89  0130
ADD 0x00 ; n             ; 8A  1200
CALL 2                   ; 8B  1B02
LOAD 0x00 ; n            ; 8C  0500
ADDI 0x01                ; 8D  0201
STORE 0x00 ; n           ; 8E  0600
JMP B1                   ; 8F  0D84
B0:
JMP 5                    ; 90  0D05

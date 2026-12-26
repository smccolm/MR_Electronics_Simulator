JMP boot
JMP readKey
JMP putChar
JMP clear
JMP lamps
JMP prompt
readKey: IN 1
RET
putChar: OUT 1
RET
clear: LOADI 12
OUT 1
RET
lamps: OUT 0
RET
boot: LOADI 90
STORE 0
CALL 3
prompt: LOADI 62
CALL 2
CALL 1
CMPI 69
JNZ prompt
CALL 1
STORE 224
CALL 4
CALL 2
JMP 5

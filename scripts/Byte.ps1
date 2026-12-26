$cli = Join-Path (Get-Location) 'tools\cli\Cli.exe'
$lab = Join-Path (Get-Location) 'examples\Byte.mrlab'
$head = '{}' | & $cli computer $lab | ConvertFrom-Json
if (!$head.ok) { throw $head.code }
$query = @{
    operation = 'preview'
    projectId = $head.projectId
    revision = $head.revision
    bit = 3
    outputBit = 4
    commands = @(
        @{action='recall'; slot=1}
        @{action='compile'; source='out(15 + 1)'; profile='learn'}
        @{action='run'}
        @{action='seek'; line=1; column=8}
    )
}
$reply = $query | ConvertTo-Json -Depth 8 -Compress | & $cli computer $lab | ConvertFrom-Json
if (!$reply.ok) { throw $reply.code }
$board = $reply.result.page.live.board
$at = $reply.result.capture.cursor
$gate = $at.slice.gates | Where-Object { $_.path -eq 'ALU/B3/H2/Carry' }
if ($at.edge -ne 8 -or $gate.value -ne 1) { throw 'Missing carry at edge 8' }
if ($board.compiled.map[1].at.column -ne 8) { throw 'Missing source operator' }
if ($reply.result.capture.current.registers.leds -ne 16) { throw 'Expected LED 4' }
$board.program.source
$board.compiled.map[1]
$gate

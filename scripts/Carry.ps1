$cli = Join-Path (Get-Location) 'tools\cli\Cli.exe'
$lab = Join-Path (Get-Location) 'examples\Bench-8.mrlab'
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
        @{action='reset'}
        @{action='run'}
        @{action='cursor'; edge=8}
    )
}
$reply = $query | ConvertTo-Json -Depth 8 -Compress | & $cli computer $lab | ConvertFrom-Json
if (!$reply.ok) { throw $reply.code }
$gate = $reply.result.capture.cursor.slice.gates | Where-Object { $_.path -eq 'ALU/B3/H2/Carry' }
$lamp = $reply.result.capture.outputs[0]
if ($gate.levels -ne '11' -or $gate.value -ne 1) { throw 'Expected a carry from bit 3' }
if ($lamp.edge -ne 12 -or $lamp.after -ne 16) { throw 'Expected LED 4 at edge 12' }
$gate
$lamp

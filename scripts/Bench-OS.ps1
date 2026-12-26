$cli = Join-Path (Get-Location) 'tools\cli\Cli.exe'
$lab = Join-Path (Get-Location) 'examples\Bench-OS.mrlab'
$head = '{}' | & $cli computer $lab | ConvertFrom-Json
if (!$head.ok) { throw $head.code }
$query = @{
    operation = 'preview'
    projectId = $head.projectId
    revision = $head.revision
    commands = @(
        @{action='recall'; slot=1}
        @{action='reboot'}
        @{action='launch'; name='Echo'; text='Z'}
        @{action='launch'; name='Landing'; text='AAAA'}
    )
}
$reply = $query | ConvertTo-Json -Depth 8 -Compress | & $cli computer $lab | ConvertFrom-Json
if (!$reply.ok) { throw $reply.code }
$cap = $reply.result.capture
$write = $cap.system.events | Where-Object { $_.kind -eq 'call' -and $_.name -eq 'Put' -and $_.a -eq 90 }
if ($write.depth -ne 2) { throw 'Expected a nested character service' }
if (!$cap.system.prompt -or !$cap.current.display.StartsWith('4+')) { throw 'Expected a successful docking and prompt' }
if ($cap.current.registers.leds -ne 16) { throw 'Expected LED 4' }
$write
$cap.system.events | Select-Object -Last 8 | Format-Table
$cap.current.display

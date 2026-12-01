$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
$output = Join-Path ([IO.Path]::GetTempPath()) ('rsagent-file-measurement-' + [Guid]::NewGuid().ToString('N') + '.exe')
$sources = @('InventoryCollector.cs', 'AgentConfig.cs', 'AgentText.cs') |
    ForEach-Object { Join-Path "$repo\src\RsAgent" $_ }
try {
    & "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:exe /main:RsAgent.FileMeasurementTests "/out:$output" `
        /r:System.Management.dll /r:System.Web.Extensions.dll $sources "$repo\tests\FileMeasurementTests.cs"
    if ($LASTEXITCODE -ne 0) { throw 'File measurement test compilation failed' }
    & $output
    if ($LASTEXITCODE -ne 0) { throw 'File measurement tests failed' }
}
finally {
    if (Test-Path -LiteralPath $output) { Remove-Item -LiteralPath $output }
}

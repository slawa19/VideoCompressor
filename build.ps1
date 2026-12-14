param([switch]$Test, [string]$Integration, [string]$Preview)
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
    New-Item -ItemType Directory -Force bin | Out-Null
    $options = @('/nologo','/langversion:5','/warnaserror+','/codepage:65001','/platform:x64','/optimize+',
        '/r:System.Drawing.dll','/r:System.Windows.Forms.dll','/r:System.Web.Extensions.dll',
        '/win32manifest:src\app.manifest','/win32icon:src\VideoCompressor.ico')
    & $csc @options /target:winexe /out:bin\VideoCompressor.exe src\*.cs
    if ($LASTEXITCODE) { throw 'Build failed' }
    if ($Test -or $Integration -or $Preview) {
        & $csc @options /main:Tests /out:bin\Tests.exe src\*.cs tests\*.cs
        if ($LASTEXITCODE) { throw 'Test build failed' }
        & .\bin\Tests.exe "input=$Integration" "preview=$Preview"
        if ($LASTEXITCODE) { throw 'Tests failed' }
    }
} finally { Pop-Location }

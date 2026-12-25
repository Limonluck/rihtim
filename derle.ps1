$ErrorActionPreference = 'Stop'
$cikti = Join-Path $PSScriptRoot 'cikti'
New-Item -ItemType Directory -Force $cikti | Out-Null
$f = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319'; $w = 'C:\Windows\System32\WinMetadata'
& "$f\csc.exe" /nologo /target:winexe /optimize /out:"$cikti\PdfOnizle.exe" /r:"$f\System.Runtime.WindowsRuntime.dll" /r:"$f\System.Runtime.dll" /r:"$f\System.Threading.Tasks.dll" /r:"$f\System.Runtime.InteropServices.WindowsRuntime.dll" /r:"$w\Windows.Foundation.winmd" /r:"$w\Windows.Data.winmd" /r:"$w\Windows.Storage.winmd" "$PSScriptRoot\kaynak\pdf\PdfOnizle.cs"
& "$f\csc.exe" /nologo /target:winexe /platform:x64 /optimize /out:"$cikti\Baglanti.exe" /r:"$f\System.Runtime.WindowsRuntime.dll" /r:"$f\System.Runtime.dll" /r:"$f\System.Runtime.InteropServices.WindowsRuntime.dll" /r:"$w\Windows.Foundation.winmd" /r:"$w\Windows.Devices.winmd" "$PSScriptRoot\kaynak\pdf\Baglanti.cs"
dotnet publish "$PSScriptRoot\kaynak" -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:DebugType=none -o "$cikti" | Select-String 'error|warn'

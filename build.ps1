$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$fx = "$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$refs = @("PresentationFramework","PresentationCore","WindowsBase") | ForEach-Object { "/r:$fx\WPF\$_.dll" }
$name = -join [char[]](0x4eca,0x65e5,0x5c0f,0x7b3a)
& "$fx\csc.exe" /nologo /codepage:65001 /target:winexe /optimize+ /out:"$name.exe" /win32icon:note.ico @refs /r:System.Xaml.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Web.Extensions.dll Model.cs Note.cs Tests.cs
if ($LASTEXITCODE) { throw 'Compile failed' }

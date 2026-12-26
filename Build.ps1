$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$out = Join-Path $root 'build'
if (-not (Test-Path -LiteralPath $out)) { New-Item -ItemType Directory -Path $out | Out-Null }
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $csc)) { throw 'Windows .NET Framework compiler not found.' }
$exe = Join-Path $out 'ReeLou-Localization-Installer.exe'
$asset = Join-Path $root 'assets\ImperialDeck.png'
$sources = @('AssemblyInfo.cs','SteamDiscovery.cs','SafeInstall.cs','MainForm.cs','RogueTheme.cs','SelfTests.cs') | ForEach-Object {Join-Path $root ('src\'+$_)}
& $csc /nologo /target:winexe /platform:anycpu /optimize+ /codepage:65001 /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Core.dll ("/resource:"+$asset+",ReeLou.RogueTraderInstaller.ImperialDeck.png") ("/out:"+$exe) $sources
if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
$test = Join-Path ([IO.Path]::GetTempPath()) ('rl-test-'+[Guid]::NewGuid().ToString('N').Substring(0,8))
New-Item -ItemType Directory -Path $test | Out-Null
$p = Start-Process -FilePath $exe -ArgumentList '--self-test',('"{0}"' -f $test) -Wait -WindowStyle Hidden -PassThru
$rep = Get-ChildItem -LiteralPath $test -Recurse -Filter report.txt -File | Select-Object -First 1
if ($rep) { Get-Content -LiteralPath $rep.FullName; Copy-Item -LiteralPath $rep.FullName -Destination (Join-Path $out "self-test-report.txt") -Force }
if ($p.ExitCode -ne 0 -or -not $rep -or -not (Select-String -LiteralPath $rep.FullName -Pattern '^TESTS PASSED: 33$' -Quiet)) {throw 'Self-test failed.'}
Get-FileHash -LiteralPath $exe -Algorithm SHA256
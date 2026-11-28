<#
  Windows forms tests (FORMS.md): each folder in samples\forms is a COBOL Windows App,
  built with the packaged SDK (run tools\package-sdk.ps1 first) and run with its user
  script (test.forms, COB_FORMS_SCRIPT): typing, clicks, Enter, closing, and EXPECT lines.
  The program's DISPLAY output and the EXPECT results must equal expected.out.

  A folder with a file named FROM-TEMPLATE starts from templates\cobol-windows-app (the
  template as shipped, its name replaced by the folder's), then adds the folder's files.
  A folder without a .csproj gets one: ScreenMode Forms.

  The forms open off the screen while the tests run; nothing is typed or clicked on the desktop.
    powershell -ExecutionPolicy Bypass -File tools\run-forms-tests.ps1 [NAME]
#>
param([string]$Only)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$ver = ([xml](Get-Content (Join-Path $root 'sdk\CobolDotNet.Sdk\CobolDotNet.Sdk.csproj'))).Project.PropertyGroup.Version
$work = 'D:\vcobol-build\forms-tests'
$fail = @(); $pass = 0; $new = 0

foreach ($dir in Get-ChildItem (Join-Path $root 'samples\forms') -Directory) {
    $n = $dir.Name
    if ($Only -and $n -ne $Only) { continue }
    $w = Join-Path $work $n
    if (Test-Path $w) { Remove-Item -Recurse -Force $w }
    New-Item -ItemType Directory $w | Out-Null
    $proj = $n
    if (Test-Path (Join-Path $dir.FullName 'FROM-TEMPLATE')) {
        $t = Join-Path $root 'templates\cobol-windows-app'
        Get-ChildItem $t -Recurse -File | Where-Object { $_.FullName -notmatch '\\(bin|obj|\.template\.config)\\' } | ForEach-Object {
            $rel = $_.FullName.Substring($t.Length + 1) -replace 'CobolWinApp1', $proj
            $dest = Join-Path $w $rel
            New-Item -ItemType Directory -Force (Split-Path $dest) | Out-Null
            $text = [IO.File]::ReadAllText($_.FullName) -replace 'CobolWinApp1', $proj -replace 'CobolDotNet\.Sdk/[0-9.]+', "CobolDotNet.Sdk/$ver"
            [IO.File]::WriteAllText($dest, $text)
        }
    }
    Get-ChildItem $dir.FullName -File | Where-Object { $_.Name -notin 'expected.out', 'FROM-TEMPLATE' } | Copy-Item -Destination $w -Force
    if (-not (Get-ChildItem $w -Filter *.csproj)) {
        Set-Content (Join-Path $w "$proj.csproj") "<Project Sdk=`"CobolDotNet.Sdk/$ver`"><PropertyGroup><ScreenMode>Forms</ScreenMode></PropertyGroup></Project>"
    }
    if (-not (Test-Path (Join-Path $w 'nuget.config'))) { Copy-Item (Join-Path $root 'templates\cobol-windows-app\nuget.config') $w }
    $proj = (Get-ChildItem $w -Filter *.csproj | Select-Object -First 1).BaseName

    Push-Location $w
    $b = dotnet build -v q -nologo 2>&1
    Pop-Location
    if ($LASTEXITCODE -ne 0) { $fail += "$n (build): " + (($b | Select-String ' error ' | Select-Object -First 3) -join "`n"); continue }
    $exe = Join-Path $w "bin\Debug\net9.0-windows\$proj.exe"
    $out = Join-Path $w 'run.out'
    $env:COB_FORMS_SCRIPT = Join-Path $w 'test.forms'
    Push-Location $w
    cmd /v:on /c "`"$exe`" < NUL > `"$out`" 2>&1 & (echo rc=!ERRORLEVEL!)>> `"$out`""
    Pop-Location
    Remove-Item Env:COB_FORMS_SCRIPT
    $exp = Join-Path $dir.FullName 'expected.out'
    if (-not (Test-Path $exp)) { Copy-Item $out $exp; $new++; "NEW   $n  (review samples\forms\$n\expected.out)"; continue }
    if ((Get-Content $exp -Raw) -ceq (Get-Content $out -Raw)) { $pass++; "PASS  $n" }
    else { $fail += "$n (output differs: compare $out with $exp)" }
}
foreach ($f in $fail) { "FAIL  $f" }
"$pass passed, $($fail.Count) failed" + $(if ($new) { ", $new new (review)" } else { "" })
exit $fail.Count

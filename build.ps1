# Builds bin\ScreenTranslate.exe and runs the logic tests.
# Needs the C# compiler of Visual Studio Build Tools and the Windows SDK metadata.
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$bin = Join-Path $root 'bin'
$framework = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319'
$gac = 'C:\Windows\Microsoft.NET\assembly\GAC_MSIL'
$winmd = Get-ChildItem 'C:\Program Files (x86)\Windows Kits\10\UnionMetadata\10.*\Windows.winmd' | Sort-Object FullName -Descending | Select-Object -First 1
if (-not $winmd) { throw 'Windows SDK metadata (Windows.winmd) not found' }

$csc = Get-ChildItem 'C:\Program Files*\Microsoft Visual Studio\*\*\MSBuild\Current\Bin\Roslyn\csc.exe' |
    Sort-Object { $_.VersionInfo.FileVersion } -Descending | Select-Object -First 1
if (-not $csc) { throw 'C# compiler (Roslyn csc.exe) not found' }

# Logic that needs no screen; the tests are compiled together with exactly these files.
$logic = 'GestureLogic', 'TextBlocks', 'ResponseParsers', 'ColorPicker', 'OverlayLayout', 'FontStyle', 'Settings', 'Trigger', 'Languages', 'AutoPause', 'HistoryStore', 'PinnedLogic', 'UpdateInfo', 'TargetText' |
    ForEach-Object { Join-Path $root "src\$_.cs" }
$common = '/nologo', '/noconfig', '/nostdlib', '/utf8output', '/optimize+', '/langversion:7.3',
    "/r:$framework\mscorlib.dll", "/r:$framework\System.dll", "/r:$framework\System.Core.dll",
    "/r:$framework\System.Drawing.dll", "/r:$framework\System.Web.Extensions.dll"

New-Item -ItemType Directory -Force $bin | Out-Null

& $csc.FullName @common /target:exe "/out:$bin\tests.exe" @logic (Join-Path $root 'tests\*.cs')
if ($LASTEXITCODE -ne 0) { throw 'tests did not compile' }
& "$bin\tests.exe"
if ($LASTEXITCODE -ne 0) { throw 'tests failed' }

$facade = { param($name) (Get-ChildItem "$gac\$name" -Recurse -Filter "$name.dll" | Select-Object -First 1).FullName }
& $csc.FullName @common /target:winexe /platform:x64 "/out:$bin\ScreenTranslate.exe" "/win32manifest:$root\app.manifest" `
    "/win32icon:$root\assets\app.ico" "/resource:$root\assets\app.ico,app.ico" "/resource:$root\assets\paused.ico,paused.ico" `
    "/r:$framework\System.Windows.Forms.dll" "/r:$framework\System.Net.Http.dll" `
    "/r:$framework\System.Runtime.WindowsRuntime.dll" `
    "/r:$(& $facade 'System.Runtime')" "/r:$(& $facade 'System.Runtime.InteropServices.WindowsRuntime')" `
    "/r:$(& $facade 'System.Threading.Tasks')" `
    "/r:$($winmd.FullName)" `
    (Join-Path $root 'src\*.cs')
if ($LASTEXITCODE -ne 0) { throw 'program did not compile' }
"built $bin\ScreenTranslate.exe"

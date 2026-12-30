# 테스트 후 dist/Haru.exe 생성.   사용: .\build.ps1  [-SkipTests]
param([switch]$SkipTests)
$ErrorActionPreference = 'Stop'

# SDK 가 있는 dotnet 을 찾는다 (PATH -> 사용자 로컬 설치)
$candidates = @((Get-Command dotnet -ErrorAction SilentlyContinue).Source, "$env:LOCALAPPDATA\Microsoft\dotnet\dotnet.exe")
$dotnet = $candidates | Where-Object { $_ -and (Test-Path $_) -and (& $_ --list-sdks) } | Select-Object -First 1
if (-not $dotnet) { throw '.NET SDK 8 이상이 필요합니다: https://dotnet.microsoft.com/download' }

$root = $PSScriptRoot
if (-not $SkipTests) {
    & $dotnet test "$root\tests\Haru.Tests\Haru.Tests.csproj" -c Release --nologo
    if ($LASTEXITCODE -ne 0) { throw '테스트 실패' }
}

& $dotnet build "$root\src\Haru\Haru.csproj" -c Release --nologo
if ($LASTEXITCODE -ne 0) { throw '빌드 실패' }

# dist/data 는 사용자 데이터이므로 건드리지 않고 exe 만 교체
New-Item -ItemType Directory -Force "$root\dist" | Out-Null
Copy-Item "$root\src\Haru\bin\Release\net48\Haru.exe" "$root\dist\Haru.exe" -Force
$exe = Get-Item "$root\dist\Haru.exe"
"완료: $($exe.FullName) ($([math]::Round($exe.Length / 1KB)) KB)"

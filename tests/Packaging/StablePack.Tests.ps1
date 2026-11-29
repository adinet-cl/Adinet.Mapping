# Run with pwsh from any directory. Uses an isolated fixture and never publishes.
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false
$scratch = Join-Path ([IO.Path]::GetTempPath()) ("adinet-stable-pack-" + [guid]::NewGuid().ToString('N'))
$repo = Join-Path $scratch 'fixture'
$out = Join-Path $scratch 'packages'
$null = New-Item -ItemType Directory -Path $repo
$url = 'https://example.invalid/org/fixture'

function Invoke-PackProbe([string]$expectedError, [string[]]$properties) {
    $log = & dotnet pack -c Release --no-restore -o $out @properties 2>&1 | Out-String
    $code = $LASTEXITCODE
    if ($log.Contains('SYNTHETIC_SECRET_MARKER')) { throw 'Origin credential appeared in pack output' }
    if ($expectedError) {
        if ($code -eq 0 -or -not $log.Contains($expectedError)) { throw $log }
    } elseif ($code -ne 0) { throw $log }
}

Push-Location $repo
try {
    Copy-Item (Join-Path $PSScriptRoot '../../src/Adinet.Mapping/Directory.Build.targets') .
    $sdkMajor = (& dotnet --version).Split('.')[0]
    Set-Content Fixture.csproj "<Project Sdk='Microsoft.NET.Sdk'><PropertyGroup><TargetFramework>net${sdkMajor}.0</TargetFramework><Version>0.1.0</Version></PropertyGroup></Project>"
    Set-Content .gitignore "bin/`nobj/"
    Set-Content NuGet.Config '<configuration><packageSources><clear/></packageSources></configuration>'
    & git init -q
    if ($LASTEXITCODE -ne 0) { throw 'git init failed' }
    & git add -- .
    if ($LASTEXITCODE -ne 0) { throw 'git add failed' }
    & git -c user.name=Fixture -c user.email=fixture@example.invalid -c commit.gpgSign=false commit -qm 'test: create isolated pack fixture'
    if ($LASTEXITCODE -ne 0) { throw 'git commit failed' }
    $commit = & git rev-parse HEAD
    foreach ($platform in @('Windows_NT', 'Unix')) {
        $query = & dotnet msbuild Fixture.csproj -nologo -t:GetAdinetOriginQuery "-p:OS=$platform" '-p:RepositoryUrl=https://example.invalid/org%2520name/fixture' -getProperty:_AdinetOriginQuery
        if ($LASTEXITCODE -ne 0) { throw 'Origin query evaluation failed' }
        $expectedQuery = if ($platform -eq 'Windows_NT') { 'https://example.invalid/org%%20name/fixture' } else { 'https://example.invalid/org%20name/fixture' }
        if ($query -cne $expectedQuery) { throw "Incorrect origin query for $platform" }
    }
    & dotnet restore --configfile NuGet.Config
    if ($LASTEXITCODE -ne 0) { throw 'fixture restore failed' }

    Invoke-PackProbe ADINET002 @('-p:RepositoryUrl=')
    & git remote add origin $url
    if ($LASTEXITCODE -ne 0) { throw 'fixture origin setup failed' }
    Invoke-PackProbe ADINET006 @("-p:RepositoryUrl=$url")
    & git update-ref refs/remotes/origin/main $commit
    if ($LASTEXITCODE -ne 0) { throw 'fixture tracking ref setup failed' }
    Invoke-PackProbe ADINET002 @('-p:RepositoryUrl=https://example.invalid/org/other')
    Add-Content .git/info/exclude 'Ignored.cs'
    Set-Content Ignored.cs 'internal class Ignored { }'
    Invoke-PackProbe ADINET005 @("-p:RepositoryUrl=$url")
    Remove-Item -LiteralPath 'Ignored.cs'
    Invoke-PackProbe ADINET003 @("--no-build", "-p:RepositoryUrl=$url")
    Invoke-PackProbe ADINET004 @("-p:RepositoryUrl=$url", '-p:RepositoryCommit=incorrect')
    Set-Content Untracked.cs '// fixture'
    Invoke-PackProbe ADINET001 @("-p:RepositoryUrl=$url")
    Invoke-PackProbe ADINET001 @("-p:RepositoryUrl=$url", '-p:PackageVersion=0.1.0+build-test')
    if (Test-Path (Join-Path $out 'Fixture.0.1.0.nupkg')) { throw 'A refused pack emitted a stable artifact' }
    Invoke-PackProbe '' @('-p:PackageVersion=0.1.0-dev.1')
    Remove-Item -LiteralPath 'Untracked.cs'
    & git remote set-url origin 'https://SYNTHETIC_SECRET_MARKER@example.invalid/org/fixture'
    Invoke-PackProbe ADINET002 @("-p:RepositoryUrl=$url", '-v:diag')
    & git remote set-url origin $url
    & git config --add remote.origin.url 'https://example.invalid/other/fixture'
    Invoke-PackProbe '' @("-p:RepositoryUrl=$url")
    Invoke-PackProbe ADINET002 @('-p:RepositoryUrl=https://example.invalid/org%GG/fixture')
    Invoke-PackProbe ADINET002 @('-p:RepositoryUrl=https://example.invalid/ORG/fixture')
    $url = 'https://example.invalid/org%20name/fixture%20name'
    & git config --replace-all remote.origin.url $url
    if ($LASTEXITCODE -ne 0) { throw 'fixture encoded origin setup failed' }
    # MSBuild command-line properties require escaping literal percent signs.
    Invoke-PackProbe '' @("-p:RepositoryUrl=$($url.Replace('%', '%25'))")

    $zip = [IO.Compression.ZipFile]::OpenRead((Join-Path $out 'Fixture.0.1.0.nupkg'))
    try {
        $reader = [IO.StreamReader]::new($zip.GetEntry('Fixture.nuspec').Open())
        try { $metadata = ([xml]$reader.ReadToEnd()).package.metadata } finally { $reader.Dispose() }
        if ($metadata.version -ne '0.1.0' -or $metadata.repository.commit -ne $commit -or
            $metadata.repository.url -ne $url) { throw 'Incorrect stable package provenance' }
    } finally { $zip.Dispose() }
    Write-Output 'STABLE_PACK_CHECKS_PASS'
} finally {
    Pop-Location
    $tempRoot = [IO.Path]::GetFullPath([IO.Path]::GetTempPath()).TrimEnd('\','/')
    $resolved = (Resolve-Path -LiteralPath $scratch).Path
    if ([IO.Path]::GetDirectoryName($resolved) -eq $tempRoot -and
        [IO.Path]::GetFileName($resolved) -match '^adinet-stable-pack-[a-f0-9]{32}$') {
        Remove-Item -LiteralPath $resolved -Recurse -Force
    }
}

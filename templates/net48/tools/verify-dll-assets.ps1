param(
    [Parameter(Mandatory = $true)][string]$ManifestPath
)

$ErrorActionPreference = 'Stop'
$manifest = Get-Content -LiteralPath $ManifestPath -Raw -Encoding UTF8 | ConvertFrom-Json
$root = Split-Path -Parent (Resolve-Path -LiteralPath $ManifestPath)
if (-not $manifest.dependencies -or @($manifest.dependencies).Count -eq 0) {
    throw '依存DLLの台帳が空です。'
}

function Test-Record($entry, [string]$name) {
    if (-not $entry.path -or $entry.sha256 -notmatch '^[a-fA-F0-9]{64}

function Test-Asset($entry, [string]$name) {
    Test-Record $entry $name
    $path = [IO.Path]::GetFullPath((Join-Path $root $entry.path))
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) {
        throw "$name のDLLが存在しません: $path"
    }
    $hash = (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash.ToUpperInvariant()
    if ($hash -ne $entry.sha256.ToUpperInvariant()) {
        throw "$name のSHA-256が台帳と一致しません。"
    }
    $identity = [Reflection.AssemblyName]::GetAssemblyName($path)
    if ($identity.Name -ne $name) {
        throw "$name のアセンブリ名が一致しません: $($identity.Name)"
    }
    $assembly = [Reflection.Assembly]::LoadFrom($path)
    $tfmAttribute = $assembly.GetCustomAttributesData() |
        Where-Object { $_.AttributeType.FullName -eq 'System.Runtime.Versioning.TargetFrameworkAttribute' } |
        Select-Object -First 1
    $tfm = if ($tfmAttribute) { [string]$tfmAttribute.ConstructorArguments[0].Value } else { '' }
    if ($tfm -ne '.NETFramework,Version=v4.8') {
        throw "$name の実アセンブリTFMがnet48ではありません: $tfm"
    }
    if ($name -eq 'OmniFileAccess') {
        $type = $assembly.GetType('OmniFileAccess.OmniFile', $true)
        $method = $type.GetMethods([Reflection.BindingFlags]'Public,Static') |
            Where-Object { $_.Name -eq 'WriteDynamicCsvAsync' } | Select-Object -First 1
        if (-not $method) { throw 'OmniFileAccessは動的CSVの新APIを公開していません。' }
    }
    Write-Output "PASS $name path=$path TFM=$tfm SHA256=$hash source=$($entry.source) usage=$($entry.usage)"
    foreach ($dependency in $assembly.GetReferencedAssemblies()) {
        Write-Output "REF $name -> $($dependency.FullName)"
    }
}

Test-Asset $manifest.OmniFileAccess 'OmniFileAccess'
Test-Asset $manifest.ApplicationLogging 'ApplicationLogging'
foreach ($entry in $manifest.dependencies) {
    Test-Record $entry '依存DLL'
    $path = [IO.Path]::GetFullPath((Join-Path $root $entry.path))
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) {
        throw "依存DLLが存在しません: $path"
    }
    $hash = (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash.ToUpperInvariant()
    if ($hash -ne $entry.sha256.ToUpperInvariant()) { throw "依存DLLのSHA-256不一致: $path" }
    $identity = [Reflection.AssemblyName]::GetAssemblyName($path)
    Write-Output "PASS dependency=$($identity.FullName) path=$path SHA256=$hash source=$($entry.source) usage=$($entry.usage)"
}
 -or
        -not $entry.source -or $entry.source.StartsWith('<') -or
        -not $entry.usage -or $entry.usage.StartsWith('<')) {
        throw "$name の取得元、SHA-256、利用条件またはパスが未記録です。"
    }
}

function Test-Asset($entry, [string]$name) {
    if (-not $entry.path -or -not $entry.sha256 -or -not $entry.source -or -not $entry.usage) {
        throw "$name の取得元、SHA-256、利用条件またはパスが未記録です。"
    }
    $path = [IO.Path]::GetFullPath((Join-Path $root $entry.path))
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) {
        throw "$name のDLLが存在しません: $path"
    }
    $hash = (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash.ToUpperInvariant()
    if ($hash -ne $entry.sha256.ToUpperInvariant()) {
        throw "$name のSHA-256が台帳と一致しません。"
    }
    $identity = [Reflection.AssemblyName]::GetAssemblyName($path)
    if ($identity.Name -ne $name) {
        throw "$name のアセンブリ名が一致しません: $($identity.Name)"
    }
    $assembly = [Reflection.Assembly]::LoadFrom($path)
    $tfmAttribute = $assembly.GetCustomAttributesData() |
        Where-Object { $_.AttributeType.FullName -eq 'System.Runtime.Versioning.TargetFrameworkAttribute' } |
        Select-Object -First 1
    $tfm = if ($tfmAttribute) { [string]$tfmAttribute.ConstructorArguments[0].Value } else { '' }
    if ($tfm -ne '.NETFramework,Version=v4.8') {
        throw "$name の実アセンブリTFMがnet48ではありません: $tfm"
    }
    if ($name -eq 'OmniFileAccess') {
        $type = $assembly.GetType('OmniFileAccess.OmniFile', $true)
        $method = $type.GetMethods([Reflection.BindingFlags]'Public,Static') |
            Where-Object { $_.Name -eq 'WriteDynamicCsvAsync' } | Select-Object -First 1
        if (-not $method) { throw 'OmniFileAccessは動的CSVの新APIを公開していません。' }
    }
    Write-Output "PASS $name path=$path TFM=$tfm SHA256=$hash source=$($entry.source) usage=$($entry.usage)"
    foreach ($dependency in $assembly.GetReferencedAssemblies()) {
        Write-Output "REF $name -> $($dependency.FullName)"
    }
}

Test-Asset $manifest.OmniFileAccess 'OmniFileAccess'
Test-Asset $manifest.ApplicationLogging 'ApplicationLogging'
foreach ($entry in $manifest.dependencies) {
    if (-not $entry.path -or -not $entry.sha256 -or -not $entry.source -or -not $entry.usage) {
        throw '依存DLLの取得元、SHA-256、利用条件またはパスが未記録です。'
    }
    $path = [IO.Path]::GetFullPath((Join-Path $root $entry.path))
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) {
        throw "依存DLLが存在しません: $path"
    }
    $hash = (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash.ToUpperInvariant()
    if ($hash -ne $entry.sha256.ToUpperInvariant()) { throw "依存DLLのSHA-256不一致: $path" }
    $identity = [Reflection.AssemblyName]::GetAssemblyName($path)
    Write-Output "PASS dependency=$($identity.FullName) path=$path SHA256=$hash source=$($entry.source) usage=$($entry.usage)"
}

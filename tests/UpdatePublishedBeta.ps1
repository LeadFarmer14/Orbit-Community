$ErrorActionPreference = 'Stop'
$repo = 'LeadFarmer14/Orbit-Community'
$fromTag = $env:ORBIT_SOURCE_BETA
$toTag = $env:ORBIT_DESTINATION_BETA
if (-not $fromTag -or -not $toTag) { throw 'Supply the published source and destination beta tags.' }
$headers = @{ Accept = 'application/vnd.github+json'; 'User-Agent' = 'Orbit-Community CI' }
if ($env:GITHUB_TOKEN) { $headers['Authorization'] = "Bearer $env:GITHUB_TOKEN" }
Add-Type -AssemblyName System.Windows.Forms
Add-Type -ReferencedAssemblies 'System.Windows.Forms.dll' -TypeDefinition @'
using System.Reflection;
using System.Windows.Forms;
public static class OrbitUpdateCiReflection {
    public static string Stage(MethodInfo method, FieldInfo offer, Form form, string folder) {
        return (string)method.Invoke(null, new object[] { folder, offer.GetValue(form) });
    }
}
'@
$folder = Join-Path ([IO.Path]::GetTempPath()) ('orbit-published-check-' + [Guid]::NewGuid().ToString('N'))
[IO.Directory]::CreateDirectory($folder) | Out-Null
$form = $null
try {
    $source = Invoke-RestMethod -Headers $headers -Uri "https://api.github.com/repos/$repo/releases/tags/$fromTag"
    $assets = @($source.assets | Where-Object { $_.name -eq 'Orbit-Community-win-x64.zip' -and $_.state -eq 'uploaded' })
    if ($assets.Count -ne 1 -or $assets[0].digest -notmatch '^sha256:[a-fA-F0-9]{64}$') { throw 'Missing official source package or digest.' }
    $expected = "https://github.com/$repo/releases/download/$fromTag/Orbit-Community-win-x64.zip"
    if ($assets[0].browser_download_url -cne $expected) { throw 'Unexpected source package URL.' }
    $zip = Join-Path $folder 'source.zip'
    Invoke-WebRequest -UseBasicParsing -Uri $expected -OutFile $zip
    if ((Get-FileHash $zip -Algorithm SHA256).Hash -ine $assets[0].digest.Substring(7)) { throw 'Source archive digest mismatch.' }
    $sourceDir = Join-Path $folder 'source'
    Expand-Archive -Path $zip -DestinationPath $sourceDir
    $binary = Join-Path $sourceDir 'Orbit.exe'
    $assembly = [Reflection.Assembly]::LoadFrom($binary)
    $orbit = $assembly.GetType('Orbit', $true)
    $form = [Activator]::CreateInstance($orbit, $true)
    $null = $form.Handle
    $instance = [Reflection.BindingFlags]'Instance, NonPublic'
    $static = [Reflection.BindingFlags]'Static, NonPublic'
    $field = $orbit.GetField('orbitUpdate', $instance)
    $check = $orbit.GetMethod('CheckForOrbitUpdate', $instance)
    $null = $check.Invoke($form, [object[]]@())
    $watch = [Diagnostics.Stopwatch]::StartNew()
    $update = $null
    while ($null -eq $update -and $watch.Elapsed.TotalSeconds -lt 30) {
        [System.Windows.Forms.Application]::DoEvents()
        $update = $field.GetValue($form)
        if ($null -eq $update) { Start-Sleep -Milliseconds 50 }
    }
    if ($null -eq $update) { throw 'Published source beta did not expose an in-app update.' }
    $offeredTag = $update.GetType().GetField('Tag').GetValue($update)
    if ($offeredTag -cne $toTag) { throw "The source beta offered $offeredTag rather than $toTag." }
    $stage = Join-Path $folder 'stage'
    [IO.Directory]::CreateDirectory($stage) | Out-Null
    $hash = [OrbitUpdateCiReflection]::Stage($orbit.GetMethod('StageOrbitExecutable', $static), $field, $form, [string]$stage)
    $next = Join-Path $stage 'next.exe'
    if (-not (Test-Path $next) -or (Get-FileHash $next -Algorithm SHA256).Hash -ine $hash) {
        throw 'The public updater did not stage a verified executable.'
    }
    Write-Output "The installed $fromTag binary offered $toTag and staged its verified public ZIP."
} finally {
    if ($null -ne $form) { $form.Dispose() }
    Remove-Item -Path $folder -Recurse -Force -ErrorAction SilentlyContinue
}

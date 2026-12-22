$ErrorActionPreference = 'Stop'
$repo = 'LeadFarmer14/Orbit-Community'
$fromTag = $env:ORBIT_SOURCE_BETA
$toTag = $env:ORBIT_DESTINATION_BETA
if (-not $fromTag -or -not $toTag) { throw 'Supply the published source and destination beta tags.' }
$headers = @{ Accept = 'application/vnd.github+json'; 'User-Agent' = 'Orbit-Community CI' }
if ($env:GITHUB_TOKEN) { $headers['Authorization'] = "Bearer $env:GITHUB_TOKEN" }
Add-Type -AssemblyName System.Windows.Forms
Add-Type -ReferencedAssemblies @('System.Windows.Forms.dll','System.Drawing.dll') -TypeDefinition @'
using System;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
public static class OrbitUpdateCiReflection {
    public static string Stage(MethodInfo method, FieldInfo offer, Form form, string folder) {
        return (string)method.Invoke(null, new object[] { folder, offer.GetValue(form) });
    }

    public static void VerifyWrench(MethodInfo paint, MethodInfo updateButton, FieldInfo fullMode, FieldInfo offer, Form form) {
        object update = offer.GetValue(form);
        if (update == null) throw new InvalidOperationException("No release was available when painting the header.");
        try {
            form.FormBorderStyle = FormBorderStyle.None;
            fullMode.SetValue(form, true);
            foreach (int width in new[] { 2560, 800 }) {
                form.ClientSize = new Size(width, width == 2560 ? 720 : 490);
                Rectangle target = (Rectangle)updateButton.Invoke(form, null);
                if (target.Width < 24 || !form.ClientRectangle.Contains(target))
                    throw new InvalidOperationException("The update button was outside the visible header.");
                offer.SetValue(form, update);
                int visible = GoldPixels(paint, form, target);
                offer.SetValue(form, null);
                int hidden = GoldPixels(paint, form, target);
                if (visible < 12 || hidden != 0)
                    throw new InvalidOperationException("Update wrench pixels did not match its state at width " + width);
            }
        } finally {
            offer.SetValue(form, update);
        }
    }

    public static void VerifyVersionBadge(MethodInfo paint, MethodInfo bounds, MethodInfo inlineDot, MethodInfo goldAction, FieldInfo state, Form form) {
        object previous = state.GetValue(form);
        if (previous == null || previous.ToString() != "Outdated")
            throw new InvalidOperationException("Published update did not set the badge to Outdated.");
        try {
            foreach (int width in new[] { 2560, 800 }) {
                form.ClientSize = new Size(width, width == 2560 ? 720 : 490);
                var target = (Rectangle)bounds.Invoke(form, null);
                if (target.Width < 100 || !form.ClientRectangle.Contains(target))
                    throw new InvalidOperationException("The version badge was outside the header.");
                state.SetValue(form, previous);
                var outdated = VersionDot(paint, inlineDot, goldAction, form, target);
                state.SetValue(form, Enum.Parse(state.FieldType, "NotChecked"));
                var neutral = VersionDot(paint, inlineDot, goldAction, form, target);
                bool expected = goldAction == null ? outdated.R >= 210 && outdated.G < 170 && outdated.B < 170 :
                    outdated.R >= 175 && outdated.G >= 135 && outdated.B < 140;
                if (!expected || neutral == outdated)
                    throw new InvalidOperationException("The public updater did not render its available update action.");
            }
        } finally {
            state.SetValue(form, previous);
        }
    }

    static Color VersionDot(MethodInfo paint, MethodInfo inlineDot, MethodInfo goldAction, Form form, Rectangle target) {
        using (var bitmap = new Bitmap(form.ClientSize.Width, form.ClientSize.Height))
        using (var graphics = Graphics.FromImage(bitmap)) {
            graphics.SetClip(target);
            using (var e = new PaintEventArgs(graphics, target))
                paint.Invoke(form, new object[] { e });
            if (goldAction != null) {
                Rectangle action = (Rectangle)goldAction.Invoke(null, new object[] { target });
                return bitmap.GetPixel(action.Left + 1, action.Top + 1);
            }
            if (inlineDot == null)
                return bitmap.GetPixel(target.Left + 13, target.Top + (target.Height - 34) / 2 + 24);
            Rectangle dot = (Rectangle)inlineDot.Invoke(null, new object[] { target });
            return bitmap.GetPixel(dot.Left + dot.Width / 2, dot.Top + dot.Height / 2);
        }
    }

    static int GoldPixels(MethodInfo paint, Form form, Rectangle target) {
        using (var bitmap = new Bitmap(form.ClientSize.Width, form.ClientSize.Height))
        using (var graphics = Graphics.FromImage(bitmap)) {
            graphics.Clear(form.BackColor);
            graphics.SetClip(target);
            using (var e = new PaintEventArgs(graphics, target))
                paint.Invoke(form, new object[] { e });
            int count = 0;
            for (int y = target.Top; y < target.Bottom; y++)
                for (int x = target.Left; x < target.Right; x++) {
                    Color pixel = bitmap.GetPixel(x, y);
                    if (pixel.R > 170 && pixel.G > 110 && pixel.B < 135) count++;
                }
            return count;
        }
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
    $instance = [Reflection.BindingFlags]'Instance, NonPublic'
    $static = [Reflection.BindingFlags]'Static, NonPublic'
    $field = $orbit.GetField('orbitUpdate', $instance)
    # Exercise the installed app's ordinary startup check; do not manually
    # call the updater entry point or click Settings → Check now.
    $form.Show()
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
    $badgeState = $orbit.GetField('checkedVersion', $instance)
    if ($null -ne $badgeState) {
        [OrbitUpdateCiReflection]::VerifyVersionBadge($orbit.GetMethod('OnPaint', $instance), $orbit.GetMethod('UpdateButton', $instance), $orbit.GetMethod('VersionStatusDot', $static), $orbit.GetMethod('VersionUpdateActionArea', $static), $badgeState, $form)
        Write-Output 'The actual installed build painted its available-update action at 2560 and 800 pixels wide.'
    } else {
        [OrbitUpdateCiReflection]::VerifyWrench($orbit.GetMethod('OnPaint', $instance),
            $orbit.GetMethod('UpdateButton', $instance), $orbit.GetField('full', $instance), $field, $form)
        Write-Output 'The actual installed build painted a gold wrench when an update was available at 2560 and 800 pixels wide.'
    }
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

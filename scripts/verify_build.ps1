$ErrorActionPreference = "Stop"

$Root = Split-Path -Parent $PSScriptRoot
$DistDir = Join-Path $Root "dist\oni-frost-hearth"
$DllPath = Join-Path $DistDir "FrostHearth.dll"
$OniDll = Join-Path $Root ".oni-refs\Assembly-CSharp.dll"
$PoPath = Join-Path $Root "assets\strings\zh_hant.po"
$RegPath = Join-Path $Root "src\Patches\BuildingRegistrationPatches.cs"
$StringsCs = Join-Path $Root "src\Strings\FrostHearthStrings.cs"

$failures = @()
function Fail($msg) {
    $script:failures += $msg
    Write-Host "  [FAIL] $msg" -ForegroundColor Red
}
function Pass($msg) {
    Write-Host "  [PASS] $msg" -ForegroundColor Green
}

Write-Host "=== FrostHearth Automated Build & Integrity Audit ===" -ForegroundColor Cyan

# 1. Verify dist files and no loose PLib.dll
if (Test-Path $DllPath) { Pass "FrostHearth.dll exists ($([math]::Round((Get-Item $DllPath).Length / 1KB, 1)) KB)" }
else { Fail "FrostHearth.dll missing at $DllPath" }

if (Test-Path (Join-Path $DistDir "PLib.dll")) { Fail "Loose PLib.dll found in dist (should be ILRepack-merged!)" }
else { Pass "No loose PLib.dll in dist/" }

foreach ($req in @("mod.yaml", "mod_info.yaml", "preview.png", "translations\zh.po", "translations\zh_hant.po", "translations\zh_tw.po")) {
    if (Test-Path (Join-Path $DistDir $req)) { Pass "Required artifact present: $req" }
    else { Fail "Missing required artifact: $req" }
}

# 2. Verify merged PLib types and all IBuildingConfig classes inside FrostHearth.dll
$fs = [System.IO.File]::OpenRead($DllPath)
$pe = [System.Reflection.PortableExecutable.PEReader]::new($fs)
$mr = [System.Reflection.Metadata.PEReaderExtensions]::GetMetadataReader($pe)

$fhTypes = @()
$configClasses = @()
$plibCount = 0
foreach ($th in $mr.TypeDefinitions) {
    $td = $mr.GetTypeDefinition($th)
    $tns = $mr.GetString($td.Namespace)
    $tn = $mr.GetString($td.Name)
    if ($tns -like "FrostHearth*") {
        $fhTypes += "$tns.$tn"
        if ($tn -like "*Config" -and $tns -eq "FrostHearth.Buildings") {
            $configClasses += $tn
        }
    } elseif ($tns -like "PeterHan.PLib*") {
        $plibCount++
    }
}
$pe.Dispose(); $fs.Dispose()

if ($plibCount -gt 100) { Pass "PLib merged cleanly ($plibCount PeterHan.PLib.* types inside FrostHearth.dll)" }
else { Fail "PLib merge incomplete ($plibCount types)" }

Write-Host "  Found $($configClasses.Count) building configs in FrostHearth.Buildings:" -ForegroundColor Cyan
$regText = Get-Content $RegPath -Raw
foreach ($cfg in ($configClasses | Sort-Object)) {
    if ($regText -match [regex]::Escape("$cfg.ID")) {
        Pass "Building registered in PlanScreen: $cfg"
    } else {
        Fail "Building NOT registered in BuildingRegistrationPatches.cs: $cfg"
    }
}

# 3. Verify every borrowed *_kanim string in src/ exists in ONI Assembly-CSharp.dll
$oniBytes = [System.IO.File]::ReadAllBytes($OniDll)
$oniT0 = [System.Text.Encoding]::Unicode.GetString($oniBytes, 0, $oniBytes.Length - ($oniBytes.Length % 2))
$oniT1 = [System.Text.Encoding]::Unicode.GetString($oniBytes, 1, $oniBytes.Length - 1 - (($oniBytes.Length - 1) % 2))
$oniKanims = New-Object System.Collections.Generic.HashSet[string]
foreach ($m in ([regex]::Matches($oniT0, "[a-z0-9_]+_kanim") + [regex]::Matches($oniT1, "[a-z0-9_]+_kanim"))) {
    [void]$oniKanims.Add($m.Value)
}

$srcKanims = Get-ChildItem (Join-Path $Root "src") -Recurse -Filter "*.cs" | ForEach-Object {
    $txt = Get-Content $_.FullName -Raw
    [regex]::Matches($txt, '"([a-z0-9_]+_kanim)"') | ForEach-Object { $_.Groups[1].Value }
} | Sort-Object -Unique

foreach ($k in $srcKanims) {
    if ($oniKanims.Contains($k)) {
        Pass "Vanilla kanim verified in Assembly-CSharp.dll: $k"
    } else {
        $baseName = $k -replace "_kanim$", ""
        $kDir = Join-Path $DistDir "anim\assets\$baseName"
        $png = Join-Path $kDir "${baseName}_0.png"
        $bld = Join-Path $kDir "${baseName}_build.bytes"
        $anm = Join-Path $kDir "${baseName}_anim.bytes"
        if ((Test-Path $png) -and (Test-Path $bld) -and (Test-Path $anm)) {
            $bHdr = [System.Text.Encoding]::ASCII.GetString([System.IO.File]::ReadAllBytes($bld)[0..3])
            $aHdr = [System.Text.Encoding]::ASCII.GetString([System.IO.File]::ReadAllBytes($anm)[0..3])
            if ($bHdr -eq "BILD" -and $aHdr -eq "ANIM") {
                Pass "Custom kanim verified in dist/anim/assets/$baseName ($bHdr+$aHdr+PNG): $k"
            } else {
                Fail "Custom kanim has invalid binary header ($bHdr/$aHdr): $k"
            }
        } else {
            Fail "Kanim NOT found in Assembly-CSharp.dll OR dist/anim/assets/${baseName}: $k"
        }
    }
}

# 4. Verify 100% Traditional Chinese translation coverage in zh_hant.po
$poText = Get-Content $PoPath -Raw
$poKeys = New-Object System.Collections.Generic.HashSet[string]
foreach ($m in [regex]::Matches($poText, 'msgctxt\s+"((?:[^"\\]|\\.)+)"\s*\r?\nmsgid\s+"(?:[^"\\]|\\.)*"\s*\r?\nmsgstr\s+"((?:[^"\\]|\\.)*)"')) {
    $k = $m.Groups[1].Value
    $v = $m.Groups[2].Value
    if (-not [string]::IsNullOrWhiteSpace($v)) {
        [void]$poKeys.Add($k)
    } else {
        Fail "Empty msgstr in zh_hant.po for key: $k"
    }
}

# 4b. Verify all Tech IDs in BuildingRegistrationPatches.cs exist in Assembly-CSharp.dll
$oniAllStr = $oniT0 + "`n" + $oniT1
$techIds = [regex]::Matches($regText, 'AddBuildingToTech\("([^"]+)"') | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique
foreach ($tid in $techIds) {
    if ($oniAllStr.Contains($tid)) { Pass "Tech ID verified in Assembly-CSharp.dll: $tid" }
    else { Fail "Tech ID NOT found in Assembly-CSharp.dll: $tid" }
}

# Extract all expected LocString keys from FrostHearthStrings.cs
$csLines = Get-Content $StringsCs
$stack = New-Object System.Collections.Generic.List[string]
$expectedKeys = @()
foreach ($line in $csLines) {
    if ($line -match 'public static class (\w+)') {
        $cname = $Matches[1]
        if ($cname -ne "FrostHearthStrings") { $stack.Add($cname) }
    } elseif ($line -match 'public static LocString (\w+)\s*=') {
        $fname = $Matches[1]
        $prefix = if ($stack[0] -eq "BUILDINGS" -or $stack[0] -eq "BUILDING") { "STRINGS." } elseif ($stack[0] -eq "OPTIONS") { "STRINGS.FROSTHEARTH." } else { "FROSTHEARTH." }
        $fullKey = $prefix + ($stack -join ".") + "." + $fname
        $expectedKeys += $fullKey
    } elseif ($line -match '^\s*\}\s*$') {
        if ($stack.Count -gt 0) { $stack.RemoveAt($stack.Count - 1) }
    }
}

$missingPo = 0
foreach ($ek in $expectedKeys) {
    if (-not $poKeys.Contains($ek)) {
        Fail "Missing zh_hant.po translation for LocString key: $ek"
        $missingPo++
    }
}
if ($missingPo -eq 0) {
    Pass "100% zh_hant.po translation coverage ($($expectedKeys.Count)/$($expectedKeys.Count) LocStrings)"
}

# 5. Verify no forbidden low-level lighting/FoW patches (Fear the Darkness red line!)
$forbiddenPatterns = @("LightGridManager", "Grid\.LightIntensity", "Grid\.Visible", "FogOfWar")
$allSrc = (Get-ChildItem (Join-Path $Root "src") -Recurse -Filter "*.cs" | ForEach-Object { Get-Content $_.FullName -Raw }) -join "`n"
foreach ($fp in $forbiddenPatterns) {
    if ($allSrc -match $fp) { Fail "Compatibility red-line violation: matched '$fp' in src/" }
    else { Pass "Fear the Darkness red-line clean (no '$fp')" }
}

Write-Host ""
if ($failures.Count -gt 0) {
    Write-Host "AUDIT FAILED with $($failures.Count) issue(s)!" -ForegroundColor Red
    exit 1
} else {
    Write-Host "ALL AUDITS PASSED! ($($configClasses.Count) buildings, $($expectedKeys.Count) zh-Hant strings, $($fhTypes.Count) FrostHearth types)" -ForegroundColor Green
}

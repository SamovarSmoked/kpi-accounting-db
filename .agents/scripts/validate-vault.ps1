param(
    [string]$ProjectRoot = ''
)

$ErrorActionPreference = 'Stop'

if ([string]::IsNullOrWhiteSpace($ProjectRoot)) {
    $ProjectRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
}

$vaultRoot = Join-Path $ProjectRoot 'context-vault'
$errors = New-Object System.Collections.Generic.List[string]

$allowedKinds = @('moc', 'rules', 'arch', 'domain', 'ops', 'roadmap', 'adr', 'git')
$allowedStatuses = @('active', 'planned', 'future', 'archived')
$allowedAreas = @('governance', 'backend', 'frontend', 'database', 'kpi', 'antifraud', 'hardware', 'rbac', 'devops')
$requiredKeys = @('id', 'title', 'kind', 'status', 'area', 'updated', 'summary', 'tags')
$extendedWordLimitFiles = @('00_INDEX.md', 'RULES.md')

function Read-Utf8Text {
    param([string]$FilePath)
    return [System.IO.File]::ReadAllText($FilePath, [System.Text.Encoding]::UTF8)
}

function Parse-YamlListField {
    param(
        [string]$Frontmatter,
        [string]$FieldName
    )
    $items = New-Object System.Collections.Generic.List[string]
    $inlinePattern = "(?m)^${FieldName}:\s*\[([^\]]*)\]"
    $inlineMatch = [regex]::Match($Frontmatter, $inlinePattern)
    if ($inlineMatch.Success) {
        $raw = $inlineMatch.Groups[1].Value
        foreach ($part in ($raw -split ',')) {
            $cleaned = $part.Trim().Trim('"').Trim("'")
            if (-not [string]::IsNullOrWhiteSpace($cleaned)) {
                $items.Add($cleaned)
            }
        }
        return $items
    }
    $blockPattern = "(?ms)^${FieldName}:\s*\r?\n((?:[ \t]*-[ \t]*[^\r\n]+\r?\n?)+)"
    $blockMatch = [regex]::Match($Frontmatter, $blockPattern)
    if ($blockMatch.Success) {
        foreach ($line in ($blockMatch.Groups[1].Value -split "\r?\n")) {
            $itemMatch = [regex]::Match($line, '^[ \t]*-[ \t]*(.+)$')
            if ($itemMatch.Success) {
                $cleaned = $itemMatch.Groups[1].Value.Trim().Trim('"').Trim("'")
                if (-not [string]::IsNullOrWhiteSpace($cleaned)) {
                    $items.Add($cleaned)
                }
            }
        }
    }
    return $items
}

function Parse-YamlScalarField {
    param(
        [string]$Frontmatter,
        [string]$FieldName
    )
    $pattern = "(?m)^${FieldName}:\s*(.+)$"
    $match = [regex]::Match($Frontmatter, $pattern)
    if ($match.Success) {
        return $match.Groups[1].Value.Trim().Trim('"').Trim("'")
    }
    return ''
}

if (-not (Test-Path $vaultRoot)) {
    Write-Output "FAIL: vault root missing: $vaultRoot"
    exit 1
}

$mdFiles = Get-ChildItem -Path $vaultRoot -Recurse -File -Filter '*.md' |
    Where-Object { $_.FullName -notmatch '\\\.obsidian\\' } |
    Sort-Object -Property FullName

$lfCheckFiles = New-Object System.Collections.Generic.List[string]
foreach ($md in $mdFiles) {
    $lfCheckFiles.Add($md.FullName)
}
$baseFile = Join-Path $vaultRoot 'Vault_Dashboard.base'
if (Test-Path $baseFile) {
    $lfCheckFiles.Add($baseFile)
}
foreach ($obsName in @('appearance.json', 'core-plugins.json', 'graph.json')) {
    $obsPath = Join-Path $vaultRoot (Join-Path '.obsidian' $obsName)
    if (Test-Path $obsPath) {
        $lfCheckFiles.Add($obsPath)
    }
}

foreach ($checkPath in $lfCheckFiles) {
    $rawContent = Read-Utf8Text -FilePath $checkPath
    if ($rawContent.Contains("`r`n")) {
        $rel = $checkPath.Substring($ProjectRoot.Length).TrimStart('\')
        $errors.Add("CRLF found (expected LF): $rel")
    }
}

$noteByBaseName = @{}
$incomingLinks = @{}
$tagCounts = @{}
$noteRecords = New-Object System.Collections.Generic.List[hashtable]

foreach ($md in $mdFiles) {
    $rel = $md.FullName.Substring($vaultRoot.Length).TrimStart('\')
    $baseKey = [System.IO.Path]::GetFileNameWithoutExtension($md.Name).ToLowerInvariant()
    $isGitEvolution = $rel.StartsWith('05_Git_Evolution\', [System.StringComparison]::OrdinalIgnoreCase)

    if ($noteByBaseName.ContainsKey($baseKey)) {
        $errors.Add("Duplicate note basename: $($md.Name)")
    }
    else {
        $noteByBaseName[$baseKey] = @{
            RelPath = $rel
            FullPath = $md.FullName
            IsGitEvolution = $isGitEvolution
        }
        $incomingLinks[$baseKey] = 0
    }

    $content = Read-Utf8Text -FilePath $md.FullName
    $fmMatch = [regex]::Match($content, '(?s)\A---\n(.*?)\n---\n?(.*)\z')
    if (-not $fmMatch.Success) {
        $errors.Add("Missing or malformed LF YAML frontmatter: $rel")
        continue
    }

    $fm = $fmMatch.Groups[1].Value
    $body = $fmMatch.Groups[2].Value

    foreach ($reqKey in $requiredKeys) {
        if (-not [regex]::IsMatch($fm, "(?m)^${reqKey}:")) {
            $errors.Add("Missing YAML field '$reqKey' in $rel")
        }
    }

    $noteKind = Parse-YamlScalarField -Frontmatter $fm -FieldName 'kind'
    $noteStatus = Parse-YamlScalarField -Frontmatter $fm -FieldName 'status'
    $noteAreas = Parse-YamlListField -Frontmatter $fm -FieldName 'area'
    $noteTags = Parse-YamlListField -Frontmatter $fm -FieldName 'tags'

    if ($allowedKinds -notcontains $noteKind) {
        $errors.Add("Invalid kind '$noteKind' in $rel")
    }
    if ($allowedStatuses -notcontains $noteStatus) {
        $errors.Add("Invalid status '$noteStatus' in $rel")
    }
    if ($noteAreas.Count -eq 0) {
        $errors.Add("Empty area list in $rel")
    }
    foreach ($a in $noteAreas) {
        if ($allowedAreas -notcontains $a) {
            $errors.Add("Invalid area '$a' in $rel")
        }
    }

    $expectedTags = New-Object System.Collections.Generic.List[string]
    if (-not [string]::IsNullOrWhiteSpace($noteKind)) {
        $expectedTags.Add("kind/$noteKind")
    }
    if (-not [string]::IsNullOrWhiteSpace($noteStatus)) {
        $expectedTags.Add("status/$noteStatus")
    }
    foreach ($a in $noteAreas) {
        $expectedTags.Add("area/$a")
    }

    foreach ($tag in $noteTags) {
        if ($tagCounts.ContainsKey($tag)) {
            $tagCounts[$tag] = $tagCounts[$tag] + 1
        }
        else {
            $tagCounts[$tag] = 1
        }

        $isValidTag = $false
        if ($tag -match '^kind/(.+)$' -and ($allowedKinds -contains $Matches[1])) {
            $isValidTag = $true
        }
        elseif ($tag -match '^status/(.+)$' -and ($allowedStatuses -contains $Matches[1])) {
            $isValidTag = $true
        }
        elseif ($tag -match '^area/(.+)$' -and ($allowedAreas -contains $Matches[1])) {
            $isValidTag = $true
        }

        if (-not $isValidTag) {
            $errors.Add("Disallowed tag '$tag' in $rel")
        }
    }

    foreach ($expTag in $expectedTags) {
        if ($noteTags -notcontains $expTag) {
            $errors.Add("Missing synced tag '$expTag' in $rel")
        }
    }

    $trimmedBody = $body.Trim()
    $wordCount = 0
    if (-not [string]::IsNullOrWhiteSpace($trimmedBody)) {
        $wordCount = ([regex]::Split($trimmedBody, '\s+') | Where-Object { $_ -ne '' }).Count
    }
    $limit = if ($extendedWordLimitFiles -contains $md.Name) { 400 } else { 360 }
    if ($wordCount -gt $limit) {
        $errors.Add("Word limit exceeded ($wordCount > $limit): $rel")
    }

    $noteRecords.Add(@{
        BaseKey = $baseKey
        RelPath = $rel
        IsGitEvolution = $isGitEvolution
        Body = $body
    })
}

foreach ($tagEntry in $tagCounts.GetEnumerator()) {
    if ($tagEntry.Value -lt 2) {
        $errors.Add("Single-use tag found ($($tagEntry.Value) note): $($tagEntry.Key)")
    }
}

foreach ($rec in $noteRecords) {
    $sanitized = [regex]::Replace($rec.Body, '(?s)```.*?```', '')
    $sanitized = [regex]::Replace($sanitized, '`[^`]+`', '')
    $linkMatches = [regex]::Matches($sanitized, '\[\[([^\]]+)\]\]')

    foreach ($lm in $linkMatches) {
        $rawTarget = $lm.Groups[1].Value
        $targetName = (($rawTarget -split '\|')[0] -split '#')[0].Trim()
        if ($targetName.EndsWith('.md', [System.StringComparison]::OrdinalIgnoreCase)) {
            $targetName = $targetName.Substring(0, $targetName.Length - 3)
        }
        $targetKey = $targetName.ToLowerInvariant()

        if (-not $noteByBaseName.ContainsKey($targetKey)) {
            $errors.Add("Broken wikilink '[[$rawTarget]]' in $($rec.RelPath)")
            continue
        }

        $targetInfo = $noteByBaseName[$targetKey]
        if ($rec.IsGitEvolution -ne $targetInfo.IsGitEvolution) {
            $errors.Add("Graph boundary violation '[[$rawTarget]]' from $($rec.RelPath) to $($targetInfo.RelPath)")
        }

        if ($targetKey -ne $rec.BaseKey) {
            $incomingLinks[$targetKey] = $incomingLinks[$targetKey] + 1
        }
    }
}

foreach ($inEntry in $incomingLinks.GetEnumerator()) {
    if ($inEntry.Value -eq 0) {
        $orphanRel = $noteByBaseName[$inEntry.Key].RelPath
        $errors.Add("Orphan note (0 incoming wikilinks): $orphanRel")
    }
}

foreach ($legacyFile in @('PROJECT_CONTEXT.md', 'PROJECT_STATUS.md')) {
    $legacyPath = Join-Path $ProjectRoot $legacyFile
    if (Test-Path $legacyPath) {
        $errors.Add("Legacy monolith still exists: $legacyFile")
    }
}

$agentsPath = Join-Path $ProjectRoot 'AGENTS.md'
if (-not (Test-Path $agentsPath)) {
    $errors.Add('Missing root AGENTS.md')
}
else {
    $agentsText = Read-Utf8Text -FilePath $agentsPath
    if (-not $agentsText.Contains('context-vault/00_INDEX.md')) {
        $errors.Add("AGENTS.md missing reference to 'context-vault/00_INDEX.md'")
    }
    if (-not $agentsText.Contains('P0 / P1 / P2')) {
        $errors.Add("AGENTS.md missing reference to 'P0 / P1 / P2'")
    }
}

if (-not (Test-Path $baseFile)) {
    $errors.Add('Missing context-vault/Vault_Dashboard.base')
}

if ($errors.Count -gt 0) {
    Write-Output "FAIL: $($errors.Count) error(s) across $($mdFiles.Count) notes"
    foreach ($err in $errors) {
        Write-Output " - $err"
    }
    exit 1
}

Write-Output "PASS: $($mdFiles.Count) notes, $($tagCounts.Count) unique tags, 0 errors"
exit 0

<#
    Builds the web pages of the notes and the project ideas.

        notes\*.md, ideas\*.md          are the sources, and readable on GitHub as they are
        notes\README.md, ideas\README.md, docs\llms.txt
                                        get their lists between <!-- list --> and <!-- end -->
        docs\notes\*.html, docs\ideas\*.html, docs\ideas\ideas.json, docs\sitemap.xml
                                        are made; do not edit them

    Usage:  powershell -NoProfile -ExecutionPolicy Bypass -File tools\Build-Site.ps1 [-Check]
    -Check writes nothing and fails if one of these files is not up to date. CI runs it.

    A source starts with a "# Title", a paragraph that sums it up, and a table of facts without headings. Links between
    files are written as on GitHub (../notes/a.md, ../src/x.cs); a link to a file that does not exist stops the build.
#>
param([switch]$Check)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$site = 'https://ahsanilya-s.github.io/claude-desktop-multi-instance/'
$repo = 'https://github.com/ahsanilya-s/claude-desktop-multi-instance'
$raw = 'https://raw.githubusercontent.com/ahsanilya-s/claude-desktop-multi-instance/main/'
$utf8 = New-Object System.Text.UTF8Encoding($false)
$stale = New-Object System.Collections.Generic.List[string]
$groups = @{
    notes = @{ Name = 'Engineering notes'; One = 'Note'; Type = 'TechArticle'; Columns = 'What it solves', 'Works with', 'Code' }
    ideas = @{ Name = 'Project ideas'; One = 'Project idea'; Type = 'Article'; Columns = 'What you build', 'Kind', 'You need', 'Level' }
}

# ---- files

function Read-Text([string]$path) { [IO.File]::ReadAllText((Join-Path $root $path), $utf8).Replace("`r`n", "`n") }

# Writes a made file if its text changed, or notes that it is not up to date.
function Set-Made([string]$path, [string]$text) {
    $full = Join-Path $root $path
    $old = if (Test-Path -LiteralPath $full) { Read-Text $path } else { '' }
    if ($old -ceq $text) { return }
    $script:stale.Add($path)
    if ($Check) { return }
    New-Item -ItemType Directory -Force -Path (Split-Path -Parent $full) | Out-Null
    [IO.File]::WriteAllText($full, $text, $utf8)
}

# ---- Markdown to HTML: the part of it that the notes and ideas use

function ConvertTo-Safe([string]$text) { $text.Replace('&', '&amp;').Replace('<', '&lt;').Replace('>', '&gt;').Replace('"', '&quot;') }

function Get-Slug([string]$heading) {
    $plain = [regex]::Replace($heading, '\[([^\]]+)\]\([^)]*\)', '$1').ToLowerInvariant()
    [regex]::Replace($plain, '[^\p{L}\p{N} _-]', '').Trim().Replace(' ', '-')
}

# Where a link of a source leads on the website. $from is its folder, "notes" or "ideas".
function Get-Target([string]$link, [string]$from) {
    if ($link -match '^(https?:|mailto:|#)') { return $link }
    $path, $anchor = $link.Split('#', 2)
    $parts = New-Object System.Collections.Generic.List[string]
    foreach ($p in ("$from/$path").Split('/')) {
        if ($p -eq '..') { $parts.RemoveAt($parts.Count - 1) } elseif ($p -and $p -ne '.') { $parts.Add($p) }
    }
    $file = $parts -join '/'
    $isFolder = [IO.Directory]::Exists("$root\$file")
    if (-not $isFolder -and -not [IO.File]::Exists("$root\$file")) { throw "$from has a link to $link, and that file does not exist." }
    $end = if ($anchor) { "#$anchor" } else { '' }
    if ($file -match '^(notes|ideas)(?:/README\.md)?$') { return $(if ($Matches[1] -eq $from) { './' } else { "../$($Matches[1])/" }) + $end }
    if ($file -cmatch '^(notes|ideas)/([a-z0-9-]+)\.md$') {
        return $(if ($Matches[1] -eq $from) { '' } else { "../$($Matches[1])/" }) + $Matches[2] + '.html' + $end
    }
    if ($file -match '^docs/(.+\.html)$') { return "../$($Matches[1])$end" }
    $kind = if ($isFolder) { 'tree' } else { 'blob' }
    return "$repo/$kind/main/$file$end"
}

# One line of text: code, links, bold and italic. What is finished waits in $kept, so that nothing changes it again.
# The three steps are made only once, because PowerShell needs milliseconds to turn a block into a delegate.
$kept = New-Object System.Collections.Generic.List[string]
$lineFrom = ''

function Add-Kept([string]$html) {
    $kept.Add($html)
    return [string][char]1 + ($kept.Count - 1) + [char]2
}

$asCode = [Text.RegularExpressions.MatchEvaluator] {
    param($m)
    Add-Kept ('<code>' + (ConvertTo-Safe $m.Groups[2].Value.Trim()) + '</code>')
}
$asAddress = [Text.RegularExpressions.MatchEvaluator] {
    param($m)
    $address = ConvertTo-Safe $m.Groups[1].Value
    Add-Kept "<a href=`"$address`">$address</a>"
}
$asLink = [Text.RegularExpressions.MatchEvaluator] {
    param($m)
    $href = ConvertTo-Safe (Get-Target $m.Groups[2].Value $lineFrom)
    (Add-Kept "<a href=`"$href`">") + $m.Groups[1].Value + (Add-Kept '</a>')
}

function ConvertTo-Line([string]$text, [string]$from) {
    $kept.Clear()
    $script:lineFrom = $from
    $text = [regex]::Replace($text, '(`+)(.+?)\1', $asCode)
    $text = [regex]::Replace($text, '<(https?://[^>\s]+)>', $asAddress)
    $text = [regex]::Replace($text, '\[((?:[^\[\]]|\[[^\]]*\])+)\]\(([^)\s]+)\)', $asLink)
    $text = ConvertTo-Safe $text
    $text = [regex]::Replace($text, '\*\*(?=\S)(.+?)(?<=\S)\*\*', '<b>$1</b>')
    $text = [regex]::Replace($text, '(?<![\w*])\*(?=[^\s*])(.+?)(?<=[^\s*])\*(?![\w*])', '<em>$1</em>')
    while ($text -match "\u0001(\d+)\u0002") { $text = $text.Replace($Matches[0], $kept[[int]$Matches[1]]) }
    return $text
}

function Split-Row([string]$line) {
    $cells = [regex]::Split($line.Trim().Trim('|'), '(?<!\\)\|')
    return , @($cells | ForEach-Object { $_.Trim().Replace('\|', '|') })
}

# Lists can hold further lines, indented, and lists.
function ConvertTo-List([string[]]$lines, [string]$from) {
    $ordered = $lines[0] -match '^\d+\.'
    $html = New-Object System.Text.StringBuilder
    [void]$html.Append($(if ($ordered) { "<ol>`n" } else { "<ul>`n" }))
    $i = 0
    while ($i -lt $lines.Count) {
        $first = [regex]::Match($lines[$i], '^(?:[-*]|\d+\.) +(.*)$')
        $text = $first.Groups[1].Value; $width = $lines[$i].Length - $text.Length; $i++
        $inner = @()
        while ($i -lt $lines.Count -and $lines[$i] -notmatch '^(?:[-*]|\d+\.) ') {
            $inner += $(if ($lines[$i].Length -ge $width) { $lines[$i].Substring($width) } else { $lines[$i].Trim() }); $i++
        }
        # Plain lines at the start go on with the text of the item.
        $n = 0
        while ($n -lt $inner.Count -and $inner[$n] -notmatch '^(?:[-*] |\d+\. |```|$)') { $text += ' ' + $inner[$n].Trim(); $n++ }
        # "- [ ] text" is a box to tick, on paper.
        $box = if ($text -match '^\[ \] ') { $text = $text.Substring(4); '&#9744; ' } else { '' }
        [void]$html.Append('<li>' + $box + (ConvertTo-Line $text $from))
        if ($n -lt $inner.Count) { [void]$html.Append("`n" + (ConvertTo-Markup ($inner[$n..($inner.Count - 1)]) $from)) }
        [void]$html.Append("</li>`n")
    }
    [void]$html.Append($(if ($ordered) { "</ol>`n" } else { "</ul>`n" }))
    return $html.ToString()
}

function ConvertTo-Markup([string[]]$lines, [string]$from) {
    $html = New-Object System.Text.StringBuilder
    $i = 0
    while ($i -lt $lines.Count) {
        $line = $lines[$i]
        if ($line -match '^\s*$' -or $line -match '^<!--.*-->$') { $i++; continue }
        if ($line -match '^```(\w*)') {
            $code = @(); $i++
            while ($lines[$i] -notmatch '^```\s*$') { $code += $lines[$i]; $i++ }
            $i++
            [void]$html.Append('<pre><code>' + (ConvertTo-Safe ($code -join "`n")) + "</code></pre>`n"); continue
        }
        if ($line -match '^(#{2,4}) (.+)$') {
            $level = $Matches[1].Length; $words = $Matches[2]
            [void]$html.Append("<h$level id=`"$(Get-Slug $words)`">$(ConvertTo-Line $words $from)</h$level>`n"); $i++; continue
        }
        $block = @(); $kind = if ($line -match '^\|') { 'table' } elseif ($line -match '^>') { 'quote' } elseif ($line -match '^(?:[-*]|\d+\.) ') { 'list' } else { 'text' }
        while ($i -lt $lines.Count) {
            $next = $lines[$i]
            if ($kind -eq 'table' -and $next -notmatch '^\|') { break }
            if ($kind -eq 'quote' -and $next -notmatch '^>') { break }
            if ($kind -eq 'text' -and $block.Count -gt 0 -and $next -match '^(?:\s*$|\||>|```|#{2,4} |[-*] |\d+\. )') { break }
            if ($kind -eq 'list' -and $next -match '^\s*$' -and ($i + 1 -ge $lines.Count -or $lines[$i + 1] -notmatch '^(?:  +\S|[-*] |\d+\. )')) { break }
            if ($kind -eq 'list' -and $next -match '^(?:\||>|```|#{2,4} )') { break }
            $block += $next; $i++
        }
        switch ($kind) {
            'table' {
                $head = Split-Row $block[0]
                [void]$html.Append("<div class=`"table`"><table>`n")
                if (($head -join '') -ne '') { [void]$html.Append('<thead><tr>' + (@($head | ForEach-Object { "<th scope=`"col`">$(ConvertTo-Line $_ $from)</th>" }) -join '') + "</tr></thead>`n") }
                [void]$html.Append("<tbody>`n")
                foreach ($row in @($block | Select-Object -Skip 2)) {
                    [void]$html.Append('<tr>' + (@((Split-Row $row) | ForEach-Object { "<td>$(ConvertTo-Line $_ $from)</td>" }) -join '') + "</tr>`n")
                }
                [void]$html.Append("</tbody></table></div>`n")
            }
            'quote' { [void]$html.Append("<blockquote>`n" + (ConvertTo-Markup @($block | ForEach-Object { $_ -replace '^> ?', '' }) $from) + "</blockquote>`n") }
            'list' { [void]$html.Append((ConvertTo-List @($block | Where-Object { $_ -notmatch '^\s*$' }) $from)) }
            default { [void]$html.Append('<p>' + (ConvertTo-Line (@($block | ForEach-Object { $_.Trim() }) -join ' ') $from) + "</p>`n") }
        }
    }
    return $html.ToString()
}

# ---- pages

# Title, summary, facts and the rest of a source, or of $text in its place.
function Get-Source([string]$folder, [string]$name, [string]$text) {
    if (-not $text) { $text = Read-Text "$folder/$name" }
    $lines = $text.TrimEnd("`n").Split("`n")
    if ($lines[0] -notmatch '^# (.+)$') { throw "$folder/$name does not start with a title." }
    $page = @{ Folder = $folder; Name = $name; Title = $Matches[1]; Facts = [ordered]@{} }
    $i = 1
    while ($lines[$i] -eq '') { $i++ }
    $sum = @()
    while ($i -lt $lines.Count -and $lines[$i] -ne '') { $sum += $lines[$i]; $i++ }
    $page.Summary = $sum -join ' '
    while ($i -lt $lines.Count -and $lines[$i] -eq '') { $i++ }
    if ($i -lt $lines.Count -and $lines[$i] -match '^\|\s*\|\s*\|$') {
        $i += 2
        while ($i -lt $lines.Count -and $lines[$i] -match '^\|') { $c = Split-Row $lines[$i]; $page.Facts[$c[0]] = $c[1]; $i++ }
    }
    $page.Body = if ($i -lt $lines.Count) { $lines[$i..($lines.Count - 1)] } else { @() }
    return $page
}

function Get-Plain([string]$text) {
    $text = [regex]::Replace($text, '\[((?:[^\[\]]|\[[^\]]*\])+)\]\([^)\s]+\)', '$1')
    return $text.Replace('**', '').Replace('`', '')
}

function ConvertTo-Date([string]$day) {
    [datetime]::ParseExact($day, 'd MMMM yyyy', [Globalization.CultureInfo]::InvariantCulture).ToString('yyyy-MM-dd')
}

function ConvertTo-JsonText([string]$text) {
    $s = $text.Replace('\', '\\').Replace('"', '\"').Replace('<', '\u003c')
    return '"' + $s + '"'
}

function Get-Html([hashtable]$page) {
    $folder = $page.Folder; $group = $groups[$folder]; $index = $page.Name -eq 'README.md'
    $file = if ($index) { '' } else { $page.Name -replace '\.md$', '.html' }
    $url = "$site$folder/$file"; $title = Get-Plain $page.Title; $about = Get-Plain $page.Summary
    $updated = $page.Facts['Updated']

    # Search engines cut titles off after about 60 letters, so a long one goes without the name of the group.
    $end = " | $(if ($index) { 'Twinstance' } else { $group.One })"
    $head = $title + $(if ($title.Length + $end.Length -le 65) { $end })
    $body = (ConvertTo-Markup $page.Body $folder)
    $crumbs = @("{ `"@type`": `"ListItem`", `"position`": 1, `"name`": `"Twinstance`", `"item`": `"$site`" }",
        "{ `"@type`": `"ListItem`", `"position`": 2, `"name`": `"$($group.Name)`", `"item`": `"$site$folder/`" }")
    if (-not $index) { $crumbs += "{ `"@type`": `"ListItem`", `"position`": 3, `"name`": $(ConvertTo-JsonText $title), `"item`": `"$url`" }" }
    $nav = @('<a href="../">Home</a>', '<a href="../faq.html">FAQ</a>', '<a href="../usage-limits.html">Usage limits</a>', '<a href="../compare.html">Compare</a>')
    foreach ($g in 'notes', 'ideas') {
        $here = if ($g -ne $folder) { '' } elseif ($index) { ' aria-current="page"' } else { ' aria-current="true"' }
        $nav += "<a href=`"$(if ($g -eq $folder) { './' } else { "../$g/" })`"$here>$(if ($g -eq 'notes') { 'Notes' } else { 'Ideas' })</a>"
    }
    $nav += "<a href=`"$repo`">GitHub</a>"
    $side = ''
    if (-not $index) {
        $facts = @($page.Facts.Keys | Where-Object { $_ -ne 'Updated' } | ForEach-Object { "<dt>$(ConvertTo-Line $_ $folder)</dt><dd>$(ConvertTo-Line $page.Facts[$_] $folder)</dd>" }) -join "`n"
        $jump = @([regex]::Matches($body, '<h2 id="([^"]+)">(.*?)</h2>') | ForEach-Object { "<li><a href=`"#$($_.Groups[1].Value)`">$([regex]::Replace($_.Groups[2].Value, '</?a[^>]*>', ''))</a></li>" }) -join "`n"
        $side = "<aside class=`"facts`">`n<dl>`n$facts`n</dl>`n<nav aria-label=`"On this page`">`n<ul>`n$jump`n</ul></nav>`n" +
        "<p><a href=`"$repo/blob/main/$folder/$($page.Name)`">Read or correct it on GitHub</a></p>`n</aside>`n"
    }
    $items = ''
    if ($index) {
        $n = 0
        $all = @([regex]::Matches($body, '<td><a href="([a-z0-9-]+\.html)">(.*?)</a></td>') | ForEach-Object {
                $n++; $name = [Net.WebUtility]::HtmlDecode([regex]::Replace($_.Groups[2].Value, '<[^>]+>', ''))
                "          { `"@type`": `"ListItem`", `"position`": $n, `"url`": `"$url$($_.Groups[1].Value)`", `"name`": $(ConvertTo-JsonText $name) }"
            })
        $items = ",`n      `"mainEntity`": {`n        `"@type`": `"ItemList`",`n        `"numberOfItems`": $n,`n        `"itemListElement`": [`n$($all -join ",`n")`n        ]`n      }"
    }
    $trail = if ($index) { '' } else { "<p class=`"crumb`"><a href=`"./`">$($group.Name)</a></p>`n" }
    $kind = if ($index) { ' data-list' } else { ' class="page"' }
    return @"
<!doctype html>
<html lang="en">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>$(ConvertTo-Safe $head)</title>
<meta name="description" content="$(ConvertTo-Safe $about)">
<link rel="canonical" href="$url">
<link rel="alternate" type="text/markdown" href="$raw$folder/$($page.Name)">
<meta property="og:type" content="article">
<meta property="og:site_name" content="Twinstance">
<meta property="og:title" content="$(ConvertTo-Safe $title)">
<meta property="og:description" content="$(ConvertTo-Safe $about)">
<meta property="og:url" content="$url">
<meta property="og:image" content="${site}assets/card-$folder.png">
<meta property="og:image:width" content="1200">
<meta property="og:image:height" content="630">
<meta property="og:image:alt" content="$($group.Name): the list of all titles">
<meta name="twitter:card" content="summary_large_image">
<meta name="theme-color" content="#f8fafc" media="(prefers-color-scheme: light)">
<meta name="theme-color" content="#131a21" media="(prefers-color-scheme: dark)">
<link rel="stylesheet" href="../assets/site.css">
<script type="application/ld+json">
{
  "@context": "https://schema.org",
  "@graph": [
    {
      "@type": "$(if ($index) { 'CollectionPage' } else { $group.Type })",
      "@id": "$url",
      "url": "$url",
      "$(if ($index) { 'name' } else { 'headline' })": $(ConvertTo-JsonText $title),
      "description": $(ConvertTo-JsonText $about),
      "inLanguage": "en",
      "dateModified": "$(ConvertTo-Date $updated)",
      "license": "$repo/blob/main/LICENSE",
      "author": { "@type": "Person", "name": "Ahsan Ilyas", "url": "https://github.com/ahsanilya-s" }$items
    },
    {
      "@type": "BreadcrumbList",
      "itemListElement": [
        $($crumbs -join ",`n        ")
      ]
    }
  ]
}
</script>
</head>
<body>
<a class="skip" href="#main">Skip to content</a>
<header class="bar"><div class="in">
  <a class="name" href="../">Twinstance</a>
  <nav aria-label="Site">
    $($nav -join "`n    ")
  </nav>
</div></header>

<main id="main"$kind>
<div class="head">
$trail<h1>$(ConvertTo-Line $page.Title $folder)</h1>
<p>$(ConvertTo-Line $page.Summary $folder)</p>
</div>
$side<div class="text">
$body</div>
</main>

<footer>
  <p>By <a rel="author" href="https://github.com/ahsanilya-s">Ahsan Ilyas</a>, software engineer, open to remote work: <a rel="me" href="https://ahsanilyas.me">ahsanilyas.me</a> &middot; <a rel="me" href="https://www.linkedin.com/in/sheikhahsanilyas">LinkedIn</a></p>
  <p>MIT licence: use, change and publish it, also in your own project &middot; <a href="$repo/issues">Report a mistake</a> &middot; <a href="$repo/discussions">Ask a question</a> &middot; Page updated $updated</p>
</footer>
<script src="../assets/site.js" defer></script>
</body>
</html>

"@.Replace("`r`n", "`n")
}

# ---- lists

# The rows of a list keep their order; what is new comes last.
function Get-Order([string]$text, [string]$folder) {
    $names = @(Get-ChildItem -LiteralPath (Join-Path $root $folder) -Filter '*.md' | Where-Object { $_.Name -cnotmatch '^[A-Z]' } | ForEach-Object { $_.Name })
    $list = [regex]::Match($text, '(?s)<!-- list -->.*?<!-- end -->').Value
    $known = @([regex]::Matches($list, '\(([a-z0-9-]+)\.md\)') | ForEach-Object { $_.Groups[1].Value + '.md' } | Where-Object { $names -contains $_ } | Select-Object -Unique)
    return @($known) + @($names | Where-Object { $known -notcontains $_ } | Sort-Object)
}

function Set-List([string]$text, [string]$list) {
    $found = [regex]::Match($text, '(?s)(<!-- list -->\n).*?(<!-- end -->)')
    if (-not $found.Success) { throw 'A file has no place for its list.' }
    return $text.Substring(0, $found.Index) + $found.Groups[1].Value + $list + $found.Groups[2].Value + $text.Substring($found.Index + $found.Length)
}

$places = New-Object System.Collections.Generic.List[string]
$plain = New-Object System.Text.StringBuilder
foreach ($folder in 'notes', 'ideas') {
    $columns = $groups[$folder].Columns
    $text = Read-Text "$folder/README.md"
    $all = @(Get-Order $text $folder | ForEach-Object { Get-Source $folder $_ })

    # A page without the facts of the list is a guide. It gets a page and a line in llms.txt, but no row.
    $pages = @($all | Where-Object { $_.Facts[$columns[0]] })
    $rows = New-Object System.Text.StringBuilder
    [void]$rows.Append('| ' + (@(@($groups[$folder].One) + $columns) -join ' | ') + " |`n")
    [void]$rows.Append('| ' + (@(1..($columns.Count + 1) | ForEach-Object { '---' }) -join ' | ') + " |`n")
    foreach ($p in $pages) {
        foreach ($c in @($columns) + 'Updated') { if (-not $p.Facts[$c]) { throw "$folder/$($p.Name) has no fact called '$c'." } }
        [void]$rows.Append("| [$($p.Title)]($($p.Name)) | " + (@($columns | ForEach-Object { $p.Facts[$_].Replace('|', '\|') }) -join ' | ') + " |`n")
    }
    $text = Set-List $text $rows.ToString()
    Set-Made "$folder/README.md" $text

    $index = Get-Source $folder 'README.md' $text
    Set-Made "docs/$folder/index.html" (Get-Html $index)
    $places.Add("$site$folder/|$(ConvertTo-Date $index.Facts['Updated'])")
    foreach ($p in $all) {
        $page = $p.Name -replace '\.md$', '.html'
        Set-Made "docs/$folder/$page" (Get-Html $p)
        $places.Add("$site$folder/$page|$(ConvertTo-Date $p.Facts['Updated'])")
    }
    [void]$plain.Append("## $($groups[$folder].Name)`n`n")
    foreach ($p in $all) { [void]$plain.Append("- [$(Get-Plain $p.Title)]($raw$folder/$($p.Name)): $(Get-Plain $p.Summary)`n") }
    [void]$plain.Append("`n")

    if ($folder -eq 'ideas') {
        $items = @($pages | ForEach-Object {
                $p = $_
                $facts = @($p.Facts.Keys | ForEach-Object { "      $(ConvertTo-JsonText $_): $(ConvertTo-JsonText (Get-Plain $p.Facts[$_]))" }) -join ",`n"
                "  {`n    `"title`": $(ConvertTo-JsonText (Get-Plain $p.Title)),`n    `"summary`": $(ConvertTo-JsonText (Get-Plain $p.Summary)),`n" +
                "    `"page`": `"$site$folder/$($p.Name -replace '\.md$', '.html')`",`n    `"markdown`": `"$raw$folder/$($p.Name)`",`n    `"facts`": {`n$facts`n    }`n  }"
            })
        Set-Made 'docs/ideas/ideas.json' ("[`n" + ($items -join ",`n") + "`n]`n")
    }
}
Set-Made 'docs/llms.txt' (Set-List (Read-Text 'docs/llms.txt') $plain.ToString())

# The pages written by hand say themselves when they last changed.
$hand = foreach ($name in 'index', 'faq', 'usage-limits', 'compare') {
    $day = [regex]::Match((Read-Text "docs/$name.html"), '"dateModified": "([\d-]+)"').Groups[1].Value
    if (-not $day) { throw "docs/$name.html does not say when it was changed." }
    "$site$(if ($name -ne 'index') { "$name.html" })|$day"
}
$lines = foreach ($p in @($hand) + $places) { $loc, $day = $p.Split('|'); "  <url><loc>$loc</loc><lastmod>$day</lastmod></url>" }
Set-Made 'docs/sitemap.xml' ("<?xml version=`"1.0`" encoding=`"UTF-8`"?>`n<urlset xmlns=`"http://www.sitemaps.org/schemas/sitemap/0.9`">`n" + ($lines -join "`n") + "`n</urlset>`n")

# A page whose source is gone.
foreach ($folder in 'notes', 'ideas') {
    foreach ($made in @(Get-ChildItem -LiteralPath (Join-Path $root "docs\$folder") -Filter '*.html' -ErrorAction SilentlyContinue)) {
        $from = if ($made.BaseName -eq 'index') { 'README' } else { $made.BaseName }
        if (Test-Path -LiteralPath (Join-Path $root "$folder\$from.md")) { continue }
        $stale.Add("docs/$folder/$($made.Name)")
        if (-not $Check) { Remove-Item -LiteralPath $made.FullName }
    }
}

if ($Check -and $stale.Count -gt 0) {
    $stale | ForEach-Object { Write-Host "  not up to date: $_" }
    throw 'Run tools\Build-Site.ps1 and commit what it changes.'
}
Write-Host "$($places.Count) pages, $($stale.Count) files changed"

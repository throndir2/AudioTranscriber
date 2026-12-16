<#
.SYNOPSIS
Publishes docs\wiki\*.md to the GitHub Wiki (https://github.com/throndir2/Scenequill/wiki).

.DESCRIPTION
Clones the wiki repository, renders the pages from docs\wiki, commits and pushes. GitHub creates the wiki
repository only after its first page is saved in the browser, so create any first page once before running this.
#>
[CmdletBinding()]
param([string]$Message = 'Update wiki from docs/wiki')
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$work = Join-Path ([IO.Path]::GetTempPath()) ('SceneQuill.Wiki.' + [guid]::NewGuid().ToString('N'))
git clone -q https://github.com/throndir2/Scenequill.wiki.git $work
if ($LASTEXITCODE -ne 0) { throw 'Could not clone the wiki. Create its first page at https://github.com/throndir2/Scenequill/wiki, then rerun.' }
try {
    $repo = 'https://github.com/throndir2/Scenequill'
    foreach ($page in Get-ChildItem (Join-Path $root 'docs\wiki') -Filter *.md -File) {
        if ($page.Name -eq 'README.md') { continue }
        # Keep contributor metadata in Git. GitHub Wiki uses page names without .md.
        $text = Get-Content -LiteralPath $page.FullName -Raw -Encoding utf8
        $text = $text -replace '(?m)^\*\*(Status|Last Updated|Audience|Last verified|Code):\*\*[^\r\n]*\r?\n', ''
        if ($page.BaseName -in '_Sidebar','_Footer') { $text = $text -replace '^#[^\r\n]+', '' }
        $text = $text -replace '\]\(\.\./', "]($repo/blob/main/docs/"
        $text = $text -replace '\]\(([\w-]+)\.md(?=[)#])', ("]($repo/wiki/" + '$1')
        [IO.File]::WriteAllText((Join-Path $work $page.Name), $text.Trim() + "`n")
    }
    git -C $work add -A
    if (git -C $work status --porcelain) {
        git -C $work commit -q -m $Message -m 'Co-authored-by: Copilot App <223556219+Copilot@users.noreply.github.com>'
        if ($LASTEXITCODE -ne 0) { throw 'The wiki commit failed.' }
        git -C $work push -q
        if ($LASTEXITCODE -ne 0) { throw 'Push to the wiki failed.' }
        'Wiki published.'
    } else { 'Wiki already up to date.' }
} finally { Remove-Item -Recurse -Force $work }

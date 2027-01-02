#requires -Version 7.0
param([Parameter(Mandatory)][string]$Directory)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot

function Read-Example([string]$file, [string]$language) {
    $text = (Get-Content -LiteralPath $file -Raw).Replace("`r`n","`n")
    $blocks = [regex]::Matches($text, '(?ms)^```' + $language + '\n(.+?)^```$')
    if ($blocks.Count -ne 1) { throw "$file 应有一个 $language 示例" }
    $blocks[0].Groups[1].Value
}

$readmes = @(Get-ChildItem $root -Filter 'README*.md')
if ($readmes.Count -ne 4) { throw '缺少四语 README' }
$page = "$root/docs/index.md"
$project = Read-Example $page xml
foreach ($lang in 'csharp','vb') {
    $code = Read-Example $page $lang
    foreach ($readme in $readmes) {
        if ((Read-Example $readme.FullName $lang) -cne $code -or (Read-Example $readme.FullName xml) -cne $project) {
            throw "$readme 与 DocFX 的示例不一致"
        }
    }
    $extension = if ($lang -eq 'csharp') { 'cs' } else { 'vb' }
    $folder = New-Item -ItemType Directory "$Directory/$lang"
    $project | Set-Content "$folder/QuickStart.$($extension)proj"
    $code | Set-Content "$folder/Program.$extension"
    dotnet build $folder -c Release -warnaserror
    if ($LASTEXITCODE) { throw "$lang 文档示例编译失败" }
    $output = dotnet run --project $folder -c Release --no-build
    if ($LASTEXITCODE -or ($output -join "`n").Trim() -cne '1.0.0.0 00:00:30') {
        throw "$lang 文档示例输出异常 $output"
    }
    Write-Host "$lang 文档示例通过 $output"
}

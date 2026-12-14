<#
.SYNOPSIS
    Marketing numbers of AnalyseTool from GitHub: downloads per release, stars, forks, views, clones, referrers.
.DESCRIPTION
    GitHub keeps traffic (views, clones, referrers) for 14 days only, so run this once a week:
    each run appends one row to docs/marketing/stats.csv and the history stays.
    Needs the GitHub CLI (gh), signed in with push access to the repository (traffic is owner-only).
.EXAMPLE
    pwsh build/Get-ReleaseStats.ps1
    pwsh build/Get-ReleaseStats.ps1 -NoSave
#>
param(
    [string]$Repo = 'Nikola1Davydov/AnalyzeTool',
    [string]$CsvPath = (Join-Path $PSScriptRoot '..\docs\marketing\stats.csv'),
    [switch]$NoSave
)
$ErrorActionPreference = 'Stop'

$releases = gh api "repos/$Repo/releases" --paginate | ConvertFrom-Json
$repoInfo = gh api "repos/$Repo" | ConvertFrom-Json
$views    = gh api "repos/$Repo/traffic/views" | ConvertFrom-Json
$clones   = gh api "repos/$Repo/traffic/clones" | ConvertFrom-Json
$referrers = @(gh api "repos/$Repo/traffic/popular/referrers" | ConvertFrom-Json)

$perRelease = $releases | ForEach-Object {
    [pscustomobject]@{
        Release   = $_.tag_name
        Published = ([datetime]$_.published_at).ToString('yyyy-MM-dd')
        Downloads = [int]($_.assets | Measure-Object download_count -Sum).Sum
    }
}
$total  = [int]($perRelease | Measure-Object Downloads -Sum).Sum
$latest = $perRelease | Select-Object -First 1

Write-Host "`nDownloads per release" -ForegroundColor Cyan
$perRelease | Format-Table -AutoSize | Out-Host
Write-Host ("Total downloads: {0}   Latest ({1}): {2}" -f $total, $latest.Release, $latest.Downloads)
Write-Host ("Stars: {0}   Forks: {1}   Watchers: {2}" -f $repoInfo.stargazers_count, $repoInfo.forks_count, $repoInfo.subscribers_count)
Write-Host ("Views (14 days): {0} / {1} unique   Clones: {2} / {3} unique" -f $views.count, $views.uniques, $clones.count, $clones.uniques)
Write-Host "`nReferrers (14 days)" -ForegroundColor Cyan
$referrers | Select-Object referrer, count, uniques | Format-Table -AutoSize | Out-Host

if (-not $NoSave) {
    $row = [pscustomobject]@{
        Date            = (Get-Date).ToString('yyyy-MM-dd')
        TotalDownloads  = $total
        LatestRelease   = $latest.Release
        LatestDownloads = $latest.Downloads
        Stars           = $repoInfo.stargazers_count
        Forks           = $repoInfo.forks_count
        Views14d        = $views.count
        UniqueViews14d  = $views.uniques
        Clones14d       = $clones.count
        TopReferrers    = ($referrers | Select-Object -First 5 | ForEach-Object { "$($_.referrer):$($_.uniques)" }) -join ' '
    }
    New-Item -ItemType Directory -Force (Split-Path $CsvPath) | Out-Null
    $row | Export-Csv -Path $CsvPath -Append -Encoding utf8
    Write-Host "Saved to $((Resolve-Path $CsvPath).Path)" -ForegroundColor Green
}

param(
  [Parameter(Mandatory)]
  [string]$ReleaseTag,

  [Parameter(Mandatory)]
  [string]$ReleaseVersion,

  [Parameter(Mandatory)]
  [string]$Repository,

  [Parameter(Mandatory)]
  [string]$GitHubServerUrl,

  [Parameter(Mandatory)]
  [string]$WinGetCreatePath
)

$ErrorActionPreference = 'Stop'

if (-not $env:WINGET_CREATE_GITHUB_TOKEN) {
  throw 'Configure the WINGET_CREATE_GITHUB_TOKEN repository secret to submit WinGet updates.'
}

$release = "$GitHubServerUrl/$Repository/releases"
$download = "$release/download/$ReleaseTag"
$x64 = "$download/dredge-$ReleaseVersion-win-x64.exe|x64"
$arm64 = "$download/dredge-$ReleaseVersion-win-arm64.exe|arm64"
$headers = @{
  Authorization = "Bearer $env:WINGET_CREATE_GITHUB_TOKEN"
  Accept = 'application/vnd.github+json'
  'X-GitHub-Api-Version' = '2022-11-28'
}
$releaseApiUri = "https://api.github.com/repos/$Repository/releases/tags/$ReleaseTag"
$releaseInfo = Invoke-RestMethod -Uri $releaseApiUri -Headers $headers
if (-not $releaseInfo.published_at) {
  throw "Release $ReleaseTag is not published; refusing to submit a WinGet update."
}
$publishedAt = [datetimeoffset]::Parse($releaseInfo.published_at).UtcDateTime

$manifestUri = "https://api.github.com/repos/microsoft/winget-pkgs/contents/manifests/v/Valleysoft/Dredge/$ReleaseVersion"
$manifest = Invoke-WebRequest -Uri $manifestUri -Headers $headers -SkipHttpErrorCheck
if ($manifest.StatusCode -eq 200) {
  Write-Host "WinGet already contains Valleysoft.Dredge $ReleaseVersion."
  exit 0
}
if ($manifest.StatusCode -ne 404) {
  throw "Could not check the WinGet manifest for version $ReleaseVersion (HTTP $($manifest.StatusCode))."
}

$title = "Update: Valleysoft.Dredge to $ReleaseVersion"
$manifestPath = "manifests/v/Valleysoft/Dredge/$ReleaseVersion/Valleysoft.Dredge.installer.yaml"
function Test-WingetUpdatePullRequest {
  param([int]$Number)

  $files = Invoke-RestMethod `
    -Uri "https://api.github.com/repos/microsoft/winget-pkgs/pulls/$Number/files?per_page=100" `
    -Headers $headers
  return @(
    $files |
      Where-Object {
        $_.filename -ceq $manifestPath -and
        $_.status -in @('added', 'modified', 'renamed')
      }
  ).Count -gt 0
}

$openQuery = "repo:microsoft/winget-pkgs is:pr is:open in:title `"$title`""
$encodedOpenQuery = [uri]::EscapeDataString($openQuery)
for ($page = 1; $page -le 10; $page++) {
  $openSearchUri = "https://api.github.com/search/issues?q=$encodedOpenQuery&per_page=100&page=$page"
  $openSearch = Invoke-RestMethod -Uri $openSearchUri -Headers $headers
  if ($openSearch.incomplete_results) {
    throw 'GitHub returned incomplete open WinGet pull request results; refusing to risk a duplicate submission.'
  }
  foreach ($item in $openSearch.items) {
    if ($item.title -ceq $title -and (Test-WingetUpdatePullRequest -Number $item.number)) {
      Write-Host "WinGet update already submitted: $($item.html_url)"
      exit 0
    }
  }
  if ($openSearch.items.Count -lt 100) {
    break
  }
}
if ($openSearch.total_count -gt 1000) {
  throw 'GitHub returned more than 1,000 open WinGet pull request matches; refusing to risk a duplicate submission.'
}

for ($page = 1; $page -le 100; $page++) {
  $pullsUri = "https://api.github.com/repos/microsoft/winget-pkgs/pulls?state=open&sort=updated&direction=desc&per_page=100&page=$page"
  $pulls = Invoke-RestMethod -Uri $pullsUri -Headers $headers
  $pastRelease = $false
  foreach ($pullRequest in $pulls) {
    if ([datetimeoffset]::Parse($pullRequest.updated_at).UtcDateTime -lt $publishedAt) {
      $pastRelease = $true
      break
    }

    if ($pullRequest.title -ceq $title) {
      if (Test-WingetUpdatePullRequest -Number $pullRequest.number) {
        Write-Host "WinGet update already submitted: $($pullRequest.html_url)"
        exit 0
      }
    }
  }
  if ($pastRelease) {
    break
  }
  if ($pulls.Count -lt 100) {
    break
  }
}
if ($page -gt 100 -and -not $pastRelease -and $pulls.Count -eq 100) {
  throw 'Could not check every open WinGet pull request; refusing to risk a duplicate submission.'
}

$query = "repo:microsoft/winget-pkgs is:pr is:closed in:title `"$title`""
$encodedQuery = [uri]::EscapeDataString($query)
$closedMatches = [System.Collections.Generic.List[object]]::new()
for ($page = 1; $page -le 10; $page++) {
  $searchUri = "https://api.github.com/search/issues?q=$encodedQuery&per_page=100&page=$page"
  $search = Invoke-RestMethod -Uri $searchUri -Headers $headers
  if ($search.incomplete_results) {
    throw 'GitHub returned incomplete WinGet pull request search results; refusing to risk a duplicate submission.'
  }
  foreach ($item in $search.items) {
    if ($item.title -ceq $title) {
      $closedMatches.Add($item)
    }
  }
  if ($search.items.Count -lt 100) {
    break
  }
}
if ($search.total_count -gt 1000) {
  throw 'GitHub returned more than 1,000 WinGet pull request matches; refusing to risk a duplicate submission.'
}

$merged = $false
$closedUnmerged = [System.Collections.Generic.List[string]]::new()
foreach ($match in $closedMatches) {
  if (-not (Test-WingetUpdatePullRequest -Number $match.number)) {
    continue
  }

  $pullRequest = Invoke-RestMethod `
    -Uri "https://api.github.com/repos/microsoft/winget-pkgs/pulls/$($match.number)" `
    -Headers $headers
  if ($pullRequest.merged_at) {
    Write-Host "WinGet update already merged: $($pullRequest.html_url)"
    $merged = $true
  } else {
    $closedUnmerged.Add($pullRequest.html_url)
  }
}

if ($merged) {
  exit 0
}
if ($closedUnmerged.Count -gt 0) {
  throw "WinGet update PR(s) were closed without merging: $($closedUnmerged -join ', '). Resolve them before retrying."
}

& $WinGetCreatePath update Valleysoft.Dredge --version $ReleaseVersion --urls $x64 $arm64 `
  --release-notes-url "$release/tag/$ReleaseTag" `
  --prtitle $title --submit --no-open
if ($LASTEXITCODE -ne 0) {
  throw "WinGet Create failed with exit code $LASTEXITCODE."
}

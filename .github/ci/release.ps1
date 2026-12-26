$v = [version](Get-Item Slova.exe).VersionInfo.FileVersion; $tag = "v$($v.ToString(3))"
if ($env:GITHUB_REF -like 'refs/tags/*' -and $tag -ne $env:GITHUB_REF_NAME) { throw "Tag $env:GITHUB_REF_NAME does not match version $v" }
$have = @(gh release list --limit 100 --json tagName --jq '.[].tagName'); if ($LASTEXITCODE) { throw 'Cannot list releases' }
if ($have -contains $tag) {
  if ($env:GITHUB_REF -like 'refs/tags/*') { gh release upload $tag Slova.exe --clobber; if ($LASTEXITCODE) { exit 1 } } else { "$tag is already released" }
} else {
  gh release create $tag Slova.exe --target $env:GITHUB_SHA --title $tag.TrimStart('v') --notes-file NOTES.md --latest
  if ($LASTEXITCODE) { exit 1 }
  "released $tag"; "tag=$tag" >> $env:GITHUB_OUTPUT
}

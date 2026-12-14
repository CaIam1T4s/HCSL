# PowerShell 7 on Windows. Reuse the two ZIPs produced by host-package.ps1.
param(
    [Parameter(Mandatory)] [string] $Packages,
    [Parameter(Mandatory)] [string] $Output,
    [string] $Compiler = "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe"
)

$ErrorActionPreference = 'Stop'
if (!$IsWindows) { throw 'Inno Setup compilation requires Windows.' }
$Compiler = (Get-Command $Compiler -ErrorAction Stop).Source
$requiredCompilerVersion = '6.5.4'
$compilerVersion = $null
$uninstallPaths = @(
    'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Inno Setup 6_is1',
    'HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\Inno Setup 6_is1'
)
foreach ($path in $uninstallPaths) {
    $displayVersion = (Get-ItemProperty -LiteralPath $path -Name DisplayVersion -ErrorAction SilentlyContinue).DisplayVersion
    if ($displayVersion -match '^\d+\.\d+\.\d+(?:\.\d+)?$') {
        $compilerVersion = $displayVersion
        break
    }
}
if (!$compilerVersion) {
    $fileVersion = (Get-Item -LiteralPath $Compiler).VersionInfo.ProductVersion
    if ($fileVersion -match '^\d+\.\d+\.\d+(?:\.\d+)?$' -and $fileVersion -ne '0.0.0.0') {
        $compilerVersion = $fileVersion
    }
}
if ($compilerVersion -notmatch "^$([regex]::Escape($requiredCompilerVersion))(?:\.|$)") {
    throw "Inno Setup $requiredCompilerVersion is required; found '$($compilerVersion ?? 'unknown')'."
}
$version = ([xml](Get-Content -Raw (Join-Path $PSScriptRoot '../Directory.Build.props'))).Project.PropertyGroup.Version
if ($version -notmatch '^\d+\.\d+\.\d+(-[a-zA-Z0-9.-]+)?$') { throw 'Invalid package version.' }
$outputDir = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Output)
$prefix = "HCSL-Host-$version-win-x64"
$temp = (New-Item -ItemType Directory (Join-Path ([IO.Path]::GetTempPath()) "hcsl-setup-$([guid]::NewGuid())")).FullName
try {
    function Expand-Payload([string] $Mode) {
        $name = "$prefix-$Mode"
        $zip = (Get-Item -LiteralPath (Join-Path $Packages "$name.zip")).FullName
        $expected = ((Get-Content -LiteralPath "$zip.sha256" -Raw).Trim() -split '\s+')[0]
        if ((Get-FileHash -LiteralPath $zip).Hash -ne $expected) { throw "Checksum mismatch: $zip" }
        [IO.Compression.ZipFile]::ExtractToDirectory($zip, $temp)
        $dir = Join-Path $temp $name
        foreach ($file in @('HCSL.Host.exe', 'HCSL.Host.runtimeconfig.json', 'daemon/HCSL.Daemon.exe',
            'daemon/HCSL.Daemon.dll', 'daemon/HCSL.Daemon.runtimeconfig.json', 'LICENSE')) {
            if (!(Test-Path -LiteralPath (Join-Path $dir $file) -PathType Leaf)) { throw "Missing payload file: $name/$file" }
        }
        if (Get-ChildItem -LiteralPath $dir -Recurse -File -Force | Where-Object Extension -in '.pdb', '.dbg') {
            throw "Unexpected debug symbols in $name"
        }
        foreach ($file in @('coreclr.dll', 'daemon/coreclr.dll')) {
            if ((Test-Path -LiteralPath (Join-Path $dir $file) -PathType Leaf) -ne ($Mode -eq 'self-contained')) {
                throw "Unexpected .NET runtime layout in $name"
            }
        }
        return $dir
    }
    $chinese = Join-Path $temp 'ChineseSimplified.isl'
    Invoke-WebRequest -Uri 'https://raw.githubusercontent.com/jrsoftware/issrc/is-6_5_4/Files/Languages/Unofficial/ChineseSimplified.isl' -OutFile $chinese
    if ((Get-FileHash -LiteralPath $chinese -Algorithm SHA256).Hash -ne 'fc1dbf303559cfefd47cf59eec7f1ad1c5fc6266ef8fa64569c13bc754adfeb4') {
        throw 'Unexpected Inno Setup Chinese translation checksum.'
    }
    # Keep the pinned upstream source intact for hash verification, then patch only this temporary copy:
    # remove four stale keys and add messages introduced by the Inno Setup 6.5.4 compiler.
    $obsoleteMessage = '^(ExtractionLabel|DownloadingLabel|ErrorFileHash1|ErrorFileHash2)='
    $translationLines = [Collections.Generic.List[string]]::new()
    foreach ($line in Get-Content -LiteralPath $chinese -Encoding utf8) {
        if ($line -notmatch $obsoleteMessage) { $translationLines.Add($line) }
    }
    $missingTranslations = @(
        'ArchiveIncorrectPassword=压缩包密码不正确'
        'ArchiveIsCorrupted=压缩包已损坏'
        'ArchiveUnsupportedFormat=不支持此压缩包格式'
        'DownloadingLabel2=正在下载文件...'
        'ErrorDownloading=下载文件时发生错误：'
        'ErrorExtracting=解压缩时发生错误：'
        'ExtractingLabel=正在解压文件...'
        'RetryCancelCancel=取消'
        'RetryCancelRetry=重试(&R)'
        'RetryCancelSelectAction=请选择操作'
        'SourceVerificationFailed=源文件验证失败：%1'
        'StatusDownloadFiles=正在下载文件...'
        'VerificationFileHashIncorrect=文件哈希值不正确'
        'VerificationFileNameIncorrect=文件名不正确'
        'VerificationFileSizeIncorrect=文件大小不正确'
        'VerificationFileTagIncorrect=文件标记不正确'
        'VerificationKeyNotFound=签名文件“%1”使用了未知密钥'
        'VerificationSignatureDoesntExist=签名文件“%1”不存在'
        'VerificationSignatureInvalid=签名文件“%1”无效'
    )
    $customMessagesIndex = $translationLines.IndexOf('[CustomMessages]')
    if ($customMessagesIndex -lt 0) { throw 'Chinese translation has no [CustomMessages] section.' }
    $translationLines.InsertRange($customMessagesIndex, [string[]]$missingTranslations)
    [IO.File]::WriteAllLines($chinese, $translationLines, [Text.UTF8Encoding]::new($false))
    $bundled = Expand-Payload 'self-contained'
    $system = Expand-Payload 'framework-dependent'
    $cleanup = Join-Path $temp 'cleanup.iss'
    $checks = Join-Path $temp 'runtime-checks.iss'
    # Delete only paths from the opposite payload, never directories or wildcard matches.
    function Get-Cleanup([string] $Old, [string] $New, [string] $Component) {
        foreach ($file in Get-ChildItem -LiteralPath $Old -File -Recurse -Force) {
            $relative = [IO.Path]::GetRelativePath($Old, $file.FullName)
            if ($relative -match '["{}*?]') { throw "Unsupported installer path: $relative" }
            if (!(Test-Path -LiteralPath (Join-Path $New $relative))) {
                'Type: files; Name: "{{app}}\{0}"; Components: {1}; Check: IsModeSwitch' -f $relative, $Component
            }
        }
    }
    @((Get-Cleanup $bundled $system 'system'); (Get-Cleanup $system $bundled 'bundled')) |
        Set-Content -LiteralPath $cleanup -Encoding utf8
    $runtimeChecks = foreach ($file in @('HCSL.Host.runtimeconfig.json', 'daemon/HCSL.Daemon.runtimeconfig.json')) {
        $config = (Get-Content -LiteralPath (Join-Path $system $file) -Raw | ConvertFrom-Json).runtimeOptions
        $frameworks = @(@($config.framework) + @($config.frameworks) | Where-Object { $_ })
        if (!$frameworks -or ($config.rollForward -and $config.rollForward -notin 'Minor', 'LatestPatch')) {
            throw "Unsupported runtime configuration: $file"
        }
        foreach ($framework in $frameworks) {
            if ($framework.name -notmatch '^Microsoft\.[A-Za-z.]+$' -or $framework.version -notmatch '^10\.0\.\d+$') {
                throw "Unexpected framework requirement in $file"
            }
            "    if not HasRuntime('$($framework.name)', '$($framework.version)') then begin"
            "      Result := FmtMessage(CustomMessage('RuntimeMissing'), ['$($framework.name)', '$($framework.version)']);"
            '      Exit;'
            '    end;'
        }
    }
    $runtimeChecks | Set-Content -LiteralPath $checks -Encoding utf8
    [void][IO.Directory]::CreateDirectory($outputDir)
    & $Compiler "/DAppVersion=$version" "/DBundledDir=$bundled" "/DSystemDir=$system" "/DOutputDir=$outputDir" `
        "/DCleanupFile=$cleanup" "/DRuntimeChecksFile=$checks" "/DChineseMessagesFile=$chinese" (Join-Path $PSScriptRoot 'host-setup.iss')
    if ($LASTEXITCODE -ne 0) { throw "ISCC exited with code $LASTEXITCODE" }
} finally {
    Remove-Item -LiteralPath $temp -Force -Recurse
}

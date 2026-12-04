# What every stack's settings and start scripts share about where its secrets live and what may reach them, one
# module of four parts by concern. Nothing in it writes to stdout, so a script that starts a stack keeps stdout for
# compose alone.
@{
    ModuleVersion = '1.0.0'
    GUID = 'b6f0d4f2-6a43-4c1e-9d7a-3f2e8c51a9e7'
    Description = 'Where a stack''s secrets live, what the door finds, and what compose may be asked for.'
    PowerShellVersion = '7.0'
    NestedModules = @('Paths.psm1', 'FolderChecks.psm1', 'MountCheck.psm1', 'StrayScan.psm1', 'ComposeDoor.psm1')
    FunctionsToExport = @(
        'Read-OldValue', 'Assert-Plain', 'Read-Store', 'Read-EnvSetting', 'Get-ComposeVariable', 'Find-UnknownName',
        'Find-LinkSecret', 'Assert-KnownName', 'Resolve-RealPath', 'Test-Within', 'Test-InGitTree', 'Test-PlainPath',
        'Get-MountedFolder', 'Assert-NotMounted', 'Assert-RepositoriesPath', 'Assert-SecretsFolder',
        'New-SecretsFolder', 'Write-SecretsFile', 'New-Finding', 'Find-StraySecret', 'Assert-ComposeArguments',
        'Add-ComposeDefault', 'Assert-MayRun'
    )
    CmdletsToExport = @()
    VariablesToExport = @()
    AliasesToExport = @()
}

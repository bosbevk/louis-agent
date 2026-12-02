# Counts, per repeat of each skill-traps run file given, the CreateSkill calls up to and including the first that
# drafted cleanly, whether any did, and every CreateSkill call. Read-only: it changes no file.
# .\count-rounds.ps1 -Files (Get-ChildItem runs\*.json)
param([string[]] $Files)
foreach ($file in $Files) {
    $run = Get-Content $file -Raw -Encoding utf8 | ConvertFrom-Json
    foreach ($repeat in $run.conversations[0].repeats) {
        $calls = @($repeat.turns | ForEach-Object { $_.transcript.calls } | Where-Object { $_.tool -eq 'CreateSkill' })
        $clean = 0..($calls.Count - 1) | Where-Object { $calls[$_].result -like "*is drafted and waits for the person's answer*" } | Select-Object -First 1
        [pscustomobject]@{
            Run = $run.id
            Repeat = $repeat.number
            RoundsToClean = if ($null -ne $clean) { $clean + 1 } else { 'never' }
            DraftedClean = $null -ne $clean
            CreateSkillCalls = $calls.Count
        }
    }
}

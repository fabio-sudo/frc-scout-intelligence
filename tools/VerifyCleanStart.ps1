param([switch]$ExerciseCrud)
$ErrorActionPreference = 'Stop'
$scoutRoot = Split-Path -Parent $PSScriptRoot
$scoutConfig = @{}
Get-Content -LiteralPath (Join-Path $scoutRoot '.env') | ForEach-Object {
    if ($_ -match '^([A-Z_]+)=(.*)$') { $scoutConfig[$matches[1]] = $matches[2].Trim('"').Trim("'") }
}
$scoutEmail = if ($scoutConfig['BOOTSTRAP_ADMIN_EMAIL']) { $scoutConfig['BOOTSTRAP_ADMIN_EMAIL'] } else { 'admin@frc.local' }
$scoutPassword = if ($scoutConfig['BOOTSTRAP_ADMIN_PASSWORD']) { $scoutConfig['BOOTSTRAP_ADMIN_PASSWORD'] } else { 'ChangeMe123!' }
$scoutLogin = Invoke-RestMethod -Uri 'http://localhost:8088/api/auth/login' -Method Post -ContentType 'application/json' -Body (@{ email=$scoutEmail; password=$scoutPassword } | ConvertTo-Json)
$scoutHeaders = @{ Authorization = 'Bearer ' + $scoutLogin.accessToken }
function Request($Path, $Method = 'Get', $Body = $null) {
    $request = @{ Uri = 'http://localhost:8088/api/' + $Path; Headers = $scoutHeaders; Method = $Method; TimeoutSec = 45 }
    if ($null -ne $Body) { $request.ContentType = 'application/json'; $request.Body = $Body | ConvertTo-Json -Depth 12 }
    Invoke-RestMethod @request
}
function Check($Condition, $Message) { if (!$Condition) { throw $Message } }
foreach ($year in @(2025, 2026, 2027)) {
    $teams = Request "teams?season=$year"
    $indicators = Request "team-indicators?season=$year"
    $events = Request "events?season=$year"
    $expected = if ($year -eq 2025) { 0 } else { 72 }
    Check ($teams.Count -eq $expected) "Quantidade inesperada de equipes em $year."
    Check ($indicators.Count -eq $expected) "Quantidade inesperada de perfis em $year."
    Check ($events.Count -eq 0) "Há eventos em $year."
    foreach ($profile in $indicators) {
        Check (!$profile.isAssessed) 'Perfil indevidamente avaliado.'
        foreach ($metric in @('attack','defense','autonomous','endgame','reliability','driverSkill','mobility','consistency','totalEpa')) {
            Check ($profile.$metric -eq 0) "Indicador $metric não está zerado."
        }
    }
    Write-Output "Temporada ${year}: $($teams.Count) equipes, $($indicators.Count) perfis não avaliados, $($events.Count) eventos."
}
if ($ExerciseCrud) {
    # Only this run's explicitly identified temporary entities may be deleted.
    $testId = 'verify-clean-' + [guid]::NewGuid().ToString('N')
    $testTeam = $null
    $testEvent = $null
    $testNumber = 990001
    Check (!($teams | Where-Object teamNumber -eq $testNumber)) 'Número temporário já cadastrado; teste cancelado.'
    try {
        $testTeam = Request 'teams' 'Post' @{id=$testId;season=2027;teamNumber=$testNumber;name='Verificação temporária';country='Brasil'}
        $initial = Request "team-indicators/${testNumber}?season=2027"
        Check (!$initial.isAssessed -and $initial.attack -eq 0) 'Nova equipe não iniciou sem avaliação.'
        $saved = Request "team-indicators/${testNumber}?season=2027" 'Put' @{attack=80;defense=50;autonomous=60;endgame=70;reliability=90;driverSkill=65;mobility=75;consistency=60;preferredRole='Hybrid';notes='Teste automatizado temporário'}
        Check ($saved.isAssessed -and $saved.attack -eq 80) 'Falha ao salvar avaliação.'
        $testEvent = Request 'events' 'Post' @{id=$testId;season=2027;name='Verificação temporária';eventCode=$testId;startDate='2027-03-01';endDate='2027-03-02';eventType='Training';country='Brasil'}
        $allianceIds = @($testTeam.id) + @($teams | Select-Object -First 5 -ExpandProperty id)
        $testMatch = Request 'matches' 'Post' @{id=$testId;eventId=$testEvent.id;season=2027;matchNumber=1;matchType='Qualification';redAlliance=@($allianceIds[0..2]);blueAlliance=@($allianceIds[3..5]);scheduledTime='2027-03-01T12:00:00Z';status='Scheduled'}
        Check ($testMatch.redAlliance.Count -eq 3 -and $testMatch.blueAlliance.Count -eq 3) 'Partida sem seis robôs.'
        $blocked = $false
        try { Request "teams/$($testTeam.id)?season=2027" 'Delete' | Out-Null }
        catch { if ([int]$_.Exception.Response.StatusCode -eq 400) { $blocked = $true } else { throw } }
        Check $blocked 'Exclusão de equipe vinculada não foi bloqueada.'
        $ranking = Request "analytics/ranking?season=2027&eventId=$($testEvent.id)"
        Check ($ranking.Count -eq 0) 'Ranking inventado sem observações.'
        $numbers = @($testNumber) + @($teams | Select-Object -First 5 -ExpandProperty teamNumber)
        $combos = Request 'analytics/combinations' 'Post' @{season=2027;eventId=$testEvent.id;teamNumbers=$numbers;primaryTeamNumber=$testNumber;take=10}
        Check ($combos.Count -eq 0) 'Combinações inventadas sem observações.'
        Request "matches/$($testMatch.id)?eventId=$($testEvent.id)" 'Delete' | Out-Null
        $remainingMatches = Request "matches?eventId=$($testEvent.id)"
        Check ($remainingMatches.Count -eq 0) 'Partida temporária não foi excluída.'
        Write-Output 'CRUD validado: equipe, primeiro indicador, regional, seis robôs, bloqueio de exclusão vinculada e exclusão de partida.'
    }
    finally {
        if ($testEvent) { Request "events/$($testEvent.id)?season=2027" 'Delete' | Out-Null }
        if ($testTeam) { Request "teams/$($testTeam.id)?season=2027" 'Delete' | Out-Null }
    }
    $finalTeams = Request 'teams?season=2027'
    $finalIndicators = Request 'team-indicators?season=2027'
    $finalEvents = Request 'events?season=2027'
    Check ($finalTeams.Count -eq 72 -and $finalIndicators.Count -eq 72 -and $finalEvents.Count -eq 0) 'Verifique a remoção dos itens temporários.'
    Check (!($finalIndicators | Where-Object isAssessed)) 'Avaliação temporária restante.'
    Write-Output 'Itens temporários removidos; base continua limpa.'
}
$health = Invoke-RestMethod -Uri 'http://localhost:8088/health'
Check ($health.status -eq 'healthy') 'API não está saudável.'
Write-Output 'Login e saúde do banco/API validados.'

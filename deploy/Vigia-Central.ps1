# Vigia da Central do TI (lado do dono). Roda a cada minuto pela tarefa "Vigia da Central do TI" da conta
# de quem instalou (Instalar-Vigia-Central.ps1), sem administrador.
# Em 02/12/2026 a Central caiu depois de reiniciar o PC e ninguem soube. Agora:
#   - 3 conferencias seguidas sem resposta (~3 min): aviso do Windows que fica na tela, com "Abrir a Central";
#   - continua fora: repete o aviso a cada 30 minutos;
#   - voltou: avisa quanto tempo ficou fora.
# O vigia interno do Pontual.Server ja religa a Central sozinho; este aviso e para quando nem ele resolve.
# Teste do aviso:  powershell -File Vigia-Central.ps1 -Teste

param(
    [string]$Url = 'http://localhost:5080/api/v1/health',
    [string]$Pasta = $PSScriptRoot,
    [int]$FalhasParaAvisar = 3,
    [int]$RepetirMinutos = 30,
    [switch]$Teste
)

$ErrorActionPreference = 'Stop'
$Estado = Join-Path $Pasta 'estado.json'
$Log = Join-Path $Pasta 'vigia.log'
$Utf8 = New-Object System.Text.UTF8Encoding($false)
$Base = ([uri]$Url).GetLeftPart([UriPartial]::Authority)

function Anotar([string]$m) {
    try { [IO.File]::AppendAllText($Log, ((Get-Date -Format 'yyyy-MM-dd HH:mm:ss') + ' ' + $m + "`r`n"), $Utf8) } catch { }
}

function Hora([datetime]$d) {
    if ($d.Date -eq (Get-Date).Date) { return $d.ToString('HH:mm') }
    return $d.ToString('dd/MM HH:mm')
}

function Duracao([timespan]$t) {
    if ($t.TotalHours -ge 1) { return ('{0} h {1} min' -f [int][math]::Floor($t.TotalHours), $t.Minutes) }
    return ('{0} min' -f [int][math]::Max(1, [math]::Round($t.TotalMinutes)))
}

function Avisar([string]$Titulo, [string]$Texto, [bool]$Fixo) {
    try {
        [void][Windows.UI.Notifications.ToastNotificationManager, Windows.UI.Notifications, ContentType = WindowsRuntime]
        [void][Windows.Data.Xml.Dom.XmlDocument, Windows.Data.Xml.Dom.XmlDocument, ContentType = WindowsRuntime]
        $t = [Security.SecurityElement]::Escape($Titulo)
        $x = [Security.SecurityElement]::Escape($Texto)
        $abrir = [Security.SecurityElement]::Escape("$Base/central/")
        $cenario = ''
        $acoes = ''
        if ($Fixo) {
            # "reminder" fica na tela ate alguem clicar.
            $cenario = ' scenario="reminder"'
            $acoes = "<actions><action content=`"Abrir a Central`" activationType=`"protocol`" arguments=`"$abrir`"/><action content=`"Fechar`" activationType=`"system`" arguments=`"dismiss`"/></actions>"
        }
        $xml = "<toast$cenario><visual><binding template=`"ToastGeneric`"><text>$t</text><text>$x</text></binding></visual>$acoes</toast>"
        $doc = New-Object Windows.Data.Xml.Dom.XmlDocument
        $doc.LoadXml($xml)
        $app = '{1AC14E77-02E7-4E5D-B744-2EB1AE5198B7}\WindowsPowerShell\v1.0\powershell.exe'
        [Windows.UI.Notifications.ToastNotificationManager]::CreateToastNotifier($app).Show([Windows.UI.Notifications.ToastNotification]::new($doc))
    }
    catch {
        Anotar ('aviso do Windows falhou: ' + $_.Exception.Message)
    }
}

if ($Teste) {
    Avisar 'Central do TI fora do ar (TESTE)' 'Isto e so um teste do vigia. Se voce esta lendo, o aviso funciona.' $true
    Anotar 'aviso de teste mostrado'
    exit 0
}

# Estado da ultima conferencia.
$foraDesde = $null; $falhas = 0; $avisadoEm = $null
if (Test-Path -LiteralPath $Estado) {
    try {
        $j = [IO.File]::ReadAllText($Estado) | ConvertFrom-Json
        if ($j.foraDesde) { $foraDesde = [datetime]$j.foraDesde }
        $falhas = [int]$j.falhas
        if ($j.avisadoEm) { $avisadoEm = [datetime]$j.avisadoEm }
    }
    catch { }
}

$agora = Get-Date
$noAr = $false
$motivo = ''
try {
    $r = Invoke-WebRequest -Uri $Url -UseBasicParsing -TimeoutSec 10
    $noAr = ($r.StatusCode -eq 200)
    if (-not $noAr) { $motivo = "resposta $($r.StatusCode)" }
}
catch { $motivo = $_.Exception.Message }

if ($noAr) {
    if ($avisadoEm -and $foraDesde) {
        $texto = 'Ficou fora das ' + (Hora $foraDesde) + ' as ' + (Hora $agora) + ' (' + (Duracao ($agora - $foraDesde)) + ').'
        Avisar 'A Central do TI voltou' $texto $false
        Anotar ('voltou. ' + $texto)
    }
    elseif ($foraDesde) {
        Anotar ('voltou sozinha antes do aviso (fora desde ' + (Hora $foraDesde) + ')')
    }
    $foraDesde = $null; $falhas = 0; $avisadoEm = $null
}
else {
    $falhas++
    if (-not $foraDesde) {
        $foraDesde = $agora
        Anotar ('sem resposta: ' + $motivo)
    }
    $repetir = $avisadoEm -and (($agora - $avisadoEm).TotalMinutes -ge $RepetirMinutos)
    if ($falhas -ge $FalhasParaAvisar -and (-not $avisadoEm -or $repetir)) {
        $texto = 'Sem resposta desde as ' + (Hora $foraDesde) + ' (' + (Duracao ($agora - $foraDesde)) + '). As atendentes ficam sem a Central ate ela voltar.'
        Avisar 'Central do TI fora do ar' $texto $true
        $avisadoEm = $agora
        Anotar ('aviso mostrado: ' + $texto)
    }
}

$novo = [ordered]@{
    foraDesde = $(if ($foraDesde) { $foraDesde.ToString('o') } else { $null })
    falhas    = $falhas
    avisadoEm = $(if ($avisadoEm) { $avisadoEm.ToString('o') } else { $null })
}
[IO.File]::WriteAllText($Estado, ($novo | ConvertTo-Json), $Utf8)

# Copia de seguranca do banco Postgres da Central do TI (banco "pontual").
# Gera F:\Pontual-Central\postgres\pontual-AAAA-MM-DD-HHmm.dump e apaga as copias com mais de 30 dias.
# A conexao vem da linha CENTRAL_POSTGRES do .env da raiz (fora do Git).
# Uso:      powershell -ExecutionPolicy Bypass -File src\installer\Backup-Postgres.ps1
# Restaurar: pg_restore -h localhost -U postgres -d <banco vazio> <arquivo.dump>

param([int]$Dias = 30)

$ErrorActionPreference = 'Stop'
$Raiz = Resolve-Path (Join-Path $PSScriptRoot '..\..')
$Destino = 'F:\Pontual-Central\postgres'
$Registro = Join-Path $Destino 'backup.log'
New-Item -ItemType Directory -Force -Path $Destino | Out-Null
function Anotar([string]$Texto) { Add-Content -LiteralPath $Registro -Value ((Get-Date -Format 'yyyy-MM-dd HH:mm:ss') + ' ' + $Texto) -Encoding UTF8 }

try {
    $linhas = Get-Content -LiteralPath (Join-Path $Raiz '.env') -Encoding UTF8
    $linha = $linhas | Where-Object { $_ -like 'CENTRAL_POSTGRES=*' } | Select-Object -First 1
    if (-not $linha) { throw 'Falta a linha CENTRAL_POSTGRES=... no .env da raiz.' }
    $partes = @{}
    foreach ($par in $linha.Substring('CENTRAL_POSTGRES='.Length).Split(';')) {
        $i = $par.IndexOf('=')
        if ($i -gt 0) { $partes[$par.Substring(0, $i).Trim()] = $par.Substring($i + 1) }
    }

    # O banco tem dois donos (Central do TI no schema public, RH no schema rh) e um nao enxerga o outro:
    # so o administrador do Postgres consegue copiar o banco inteiro.
    $admin = @{}
    foreach ($l in $linhas) {
        if ($l -match '^(POSTGRES_USER|POSTGRES_PASSWORD)=(.*)$') { $admin[$Matches[1].ToUpperInvariant()] = $Matches[2] }
    }
    if (-not $admin['POSTGRES_USER'] -or -not $admin['POSTGRES_PASSWORD']) { throw 'Faltam POSTGRES_USER e POSTGRES_PASSWORD (administrador) no .env da raiz.' }
    $partes['Username'] = $admin['POSTGRES_USER']
    $partes['Password'] = $admin['POSTGRES_PASSWORD']

    $pgDump = Get-ChildItem 'F:\Program Files\PostgreSQL\*\bin\pg_dump.exe' -ErrorAction SilentlyContinue | Sort-Object FullName -Descending | Select-Object -First 1
    if (-not $pgDump) { throw 'pg_dump.exe nao encontrado em F:\Program Files\PostgreSQL.' }

    $arquivo = Join-Path $Destino ('pontual-' + (Get-Date -Format 'yyyy-MM-dd-HHmm') + '.dump')
    $env:PGPASSWORD = $partes['Password']
    try {
        & $pgDump.FullName -h $partes['Host'] -p $partes['Port'] -U $partes['Username'] -d $partes['Database'] -Fc -f $arquivo
        if ($LASTEXITCODE -ne 0) { throw "pg_dump terminou com erro $LASTEXITCODE." }
    }
    finally { Remove-Item Env:PGPASSWORD -ErrorAction SilentlyContinue }

    $tamanho = (Get-Item -LiteralPath $arquivo).Length
    if ($tamanho -lt 10KB) { throw "A copia ficou pequena demais ($tamanho bytes)." }
    Anotar ("copia feita: $arquivo (" + [math]::Round($tamanho / 1MB, 1) + ' MB)')

    Get-ChildItem -LiteralPath $Destino -Filter 'pontual-*.dump' |
        Where-Object { $_.LastWriteTime -lt (Get-Date).AddDays(-$Dias) } |
        ForEach-Object { Remove-Item -LiteralPath $_.FullName -Force -Confirm:$false; Anotar "copia antiga apagada: $($_.Name)" }
}
catch {
    Anotar ('ERRO: ' + $_.Exception.Message)
    exit 1
}
exit 0

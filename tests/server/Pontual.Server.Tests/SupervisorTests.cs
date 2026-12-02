namespace Pontual.Server.Tests;

/// <summary>Vigia da Central: só o executável publicado vira vigia, e a espera entre religadas cresce até 1 minuto.</summary>
public sealed class SupervisorTests
{
    private const string Publicado = @"F:\Projetos\Terminal-Pontual\dist\Central-do-TI\Pontual.Server.exe";

    private static Func<string, string?> Ambiente(params (string Nome, string Valor)[] variaveis) =>
        nome => variaveis.FirstOrDefault(v => v.Nome == nome).Valor;

    [Fact]
    public void Executavel_publicado_vira_vigia()
    {
        Assert.True(Supervisor.ShouldSupervise(Publicado, Ambiente(), isWindows: true));
        Assert.True(Supervisor.ShouldSupervise(Publicado, Ambiente(("ASPNETCORE_ENVIRONMENT", "Production")), isWindows: true));
    }

    [Theory]
    [InlineData(@"C:\Program Files\dotnet\dotnet.exe")]
    [InlineData(@"F:\x\testhost.exe")]
    [InlineData("")]
    [InlineData(null)]
    public void Testes_e_dotnet_nao_viram_vigia(string? caminho) =>
        Assert.False(Supervisor.ShouldSupervise(caminho, Ambiente(), isWindows: true));

    [Fact]
    public void A_copia_aberta_pelo_vigia_roda_a_Central() =>
        Assert.False(Supervisor.ShouldSupervise(Publicado, Ambiente((Supervisor.ChildVariable, "1")), isWindows: true));

    [Fact]
    public void Da_para_desligar_o_vigia() =>
        Assert.False(Supervisor.ShouldSupervise(Publicado, Ambiente((Supervisor.DisableVariable, "1")), isWindows: true));

    [Theory]
    [InlineData("ASPNETCORE_ENVIRONMENT")]
    [InlineData("DOTNET_ENVIRONMENT")]
    public void Dotnet_run_em_desenvolvimento_nao_vira_vigia(string variavel) =>
        Assert.False(Supervisor.ShouldSupervise(Publicado, Ambiente((variavel, "Development")), isWindows: true));

    [Fact]
    public void Fora_do_Windows_nao_vira_vigia() =>
        Assert.False(Supervisor.ShouldSupervise("/opt/Pontual.Server.exe", Ambiente(), isWindows: false));

    [Fact]
    public void Espera_comeca_em_5s_e_dobra_ate_60s_quando_cai_logo()
    {
        var logo = TimeSpan.FromSeconds(3);
        var espera = Supervisor.NextDelay(logo, TimeSpan.Zero);
        var vistas = new List<double>();
        for (var i = 0; i < 6; i++)
        {
            vistas.Add(espera.TotalSeconds);
            espera = Supervisor.NextDelay(logo, espera);
        }

        Assert.Equal(new double[] { 5, 10, 20, 40, 60, 60 }, vistas);
    }

    [Fact]
    public void Se_ficou_no_ar_um_tempo_a_espera_volta_a_5s() =>
        Assert.Equal(TimeSpan.FromSeconds(5), Supervisor.NextDelay(TimeSpan.FromMinutes(30), TimeSpan.FromSeconds(60)));
}

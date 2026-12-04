namespace Pontual.Server.Data;

/// <summary>
/// Um tipo de cliente do funil de atendimento (ex.: "Portabilidade INSS", "SIAPE"). O cliente com a etiqueta de tráfego
/// manda a primeira mensagem; a Central reconhece o tipo por ela e manda a saudação do tipo, no jeito da atendente.
/// Ver <c>FunnelAgent</c>.
/// </summary>
public sealed class FunnelType
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    /// <summary>Do que se trata o tipo e como reconhecer: é o que a IA lê quando a frase não bate.</summary>
    public string Description { get; set; } = "";
    /// <summary>Frases que o cliente manda neste tipo (o texto pronto do anúncio e variações), uma por linha.</summary>
    public string Examples { get; set; } = "";
    /// <summary>Palavras que mostram o convênio deste tipo ("aposentado", "exército", "prefeitura"), uma por linha. Ver <c>FunnelAgent.ByKeyword</c>.</summary>
    public string Keywords { get; set; } = "";
    /// <summary>O passo a passo do atendimento deste tipo, uma etapa por linha. A saudação puxa a primeira.</summary>
    public string Steps { get; set; } = "";
    /// <summary>A saudação geral do tipo, para quando a atendente do cliente não tem a dela. {nome} = primeiro nome do cliente.</summary>
    public string Greeting { get; set; } = "";
    public bool Enabled { get; set; } = true;
    public int Order { get; set; }
    public string UpdatedBy { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

/// <summary>A saudação de um tipo no jeito de uma atendente. Montada pela IA com as conversas reais dela; dá para editar.</summary>
public sealed class FunnelGreeting
{
    public long Id { get; set; }
    public Guid TypeId { get; set; }
    /// <summary>O nome da atendente como o CRM mostra (o mesmo do Responsável).</summary>
    public string Attendant { get; set; } = "";
    public string Text { get; set; } = "";
    /// <summary>"ia" quando a IA montou; "pessoa" quando alguém editou na Central.</summary>
    public string Source { get; set; } = "";
    public string UpdatedBy { get; set; } = "";
    public DateTime UpdatedAt { get; set; }
}

/// <summary>Um cliente de tráfego que mandou mensagem e entrou no funil: o tipo achado, a saudação e a etapa em que está.</summary>
public sealed class FunnelLead
{
    public Guid Id { get; set; }
    public string ConversationId { get; set; } = "";
    public string Phone { get; set; } = "";
    public string Contact { get; set; } = "";
    /// <summary>A linha de WhatsApp do CRM (conversa.linha.id) e o nome dela.</summary>
    public string LineId { get; set; } = "";
    public string LineName { get; set; } = "";
    /// <summary>A atendente dona do cliente no CRM (Responsável), ou a dona da linha.</summary>
    public string Attendant { get; set; } = "";
    public Guid? TypeId { get; set; }
    public string TypeName { get; set; } = "";
    /// <summary>Como o tipo foi achado: frase, palavra, semelhanca, ia, padrao ou pessoa.</summary>
    public string TypeHow { get; set; } = "";
    /// <summary>O convênio exato que o cliente disse ("Prefeitura de Anápolis", "Governo de Goiás", "Exército"); vazio se não disse.</summary>
    public string Agreement { get; set; } = "";
    public string FirstMessage { get; set; } = "";
    /// <summary>O texto que foi ao cliente.</summary>
    public string Greeting { get; set; } = "";
    /// <summary>Ver <c>FunnelLeadStatus</c>.</summary>
    public string Status { get; set; } = "";
    public string Reason { get; set; } = "";
    /// <summary>Ver <c>FunnelAgent.Stages</c>.</summary>
    public string Stage { get; set; } = "";
    /// <summary>A coluna do cartão do cliente no CRM, como o CRM escreve (de onde a etapa veio).</summary>
    public string CrmStage { get; set; } = "";
    /// <summary>O aviso do CRM da primeira mensagem.</summary>
    public long EventId { get; set; }
    /// <summary>Hora da primeira mensagem do cliente.</summary>
    public DateTime MessageAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public DateTime? GreetedAt { get; set; }
    public DateTime? StageAt { get; set; }
}

public static class FunnelLeadStatus
{
    /// <summary>A saudação foi ao cliente.</summary>
    public const string Sent = "sent";
    /// <summary>O tipo não foi reconhecido (ou o tipo não tem saudação): espera alguém escolher na Central.</summary>
    public const string Waiting = "waiting";
    /// <summary>Não vai saudação: atendente já respondeu, cliente antigo, tipo desligado…</summary>
    public const string Skipped = "skipped";
    /// <summary>O CRM recusou o envio.</summary>
    public const string Failed = "failed";
}

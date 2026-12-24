namespace MineSolver.Automation;

/// <summary>O que se sabe de um clique depois de enviado.</summary>
public enum Delivery
{
    /// <summary>Pressionado no ponto pedido e solto.</summary>
    Delivered,
    /// <summary>Certamente não chegou ao jogo.</summary>
    Discarded,
    /// <summary>Não há como saber se chegou, ou se o botão foi solto. Nunca é repetido, e a automação para.</summary>
    Uncertain,
}

public static class DeliveryRules
{
    /// <param name="sent">O Windows aceitou o envio.</param>
    /// <param name="blocked">Por que o filtro descartou o clique, se descartou.</param>
    /// <param name="pressed">O filtro viu o botão ser pressionado no ponto pedido e deixou passar.</param>
    /// <param name="released">O filtro viu o botão ser solto dentro do prazo.</param>
    /// <param name="late">O filtro demorou a responder. O Windows deixa de esperar por um filtro lento, e aí a recusa pode não valer.</param>
    public static (Delivery Result, string? Why) Judge(bool sent, string? blocked, bool pressed, bool released, bool late = false) => (sent, blocked, pressed, released) switch
    {
        (false, _, _, _) => (Delivery.Discarded, "O Windows recusou o envio do clique."),
        // O filtro também descarta a soltura do clique que ele recusou: não sobra botão pressionado.
        (_, { } why, _, _) when !late => (Delivery.Discarded, $"Clique descartado antes de chegar ao jogo: {why}"),
        (_, _, true, true) => (Delivery.Delivered, null),
        (_, _, true, false) => (Delivery.Uncertain, "O clique foi enviado, mas o Windows não confirmou a soltura do botão. Ele não será repetido. Confira o jogo antes de continuar."),
        _ => (Delivery.Uncertain, "Não foi possível confirmar a entrega do clique. Ele não será repetido. Confira o jogo antes de continuar."),
    };
}

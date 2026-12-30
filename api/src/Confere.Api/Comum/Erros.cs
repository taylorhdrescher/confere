using Confere.Dominio;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Confere.Api.Comum;

/// <summary>O recurso não existe, ou é de outra loja (respondemos igual, para não revelar que existe).</summary>
public sealed class NaoEncontradoException(string message) : Exception(message)
{
    public NaoEncontradoException() : this("Não encontrado.") { }
    public NaoEncontradoException(string message, Exception inner) : this(message) => _ = inner;
}

/// <summary>
/// Transforma as exceções em respostas no formato Problem Details (RFC 9457),
/// com mensagem que dá para mostrar na tela. Erro inesperado não vaza detalhes.
/// </summary>
public sealed partial class TratadorDeErros(IProblemDetailsService problemas, ILogger<TratadorDeErros> log) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(httpContext);
        var (status, titulo, detalhe) = exception switch
        {
            RegraException e => (StatusCodes.Status422UnprocessableEntity, "Não deu", e.Message),
            NaoEncontradoException e => (StatusCodes.Status404NotFound, "Não encontrado", e.Message),
            DbUpdateConcurrencyException => (StatusCodes.Status409Conflict, "Conflito", "Outra pessoa mexeu nisso agora mesmo. Atualize e tente de novo."),
            BadHttpRequestException e => (StatusCodes.Status400BadRequest, "Pedido inválido", e.Message),
            _ => (StatusCodes.Status500InternalServerError, "Erro", "Algo deu errado do nosso lado. Tente de novo."),
        };
        if (status == StatusCodes.Status500InternalServerError) Falhou(log, exception);

        httpContext.Response.StatusCode = status;
        return await problemas.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = new ProblemDetails { Status = status, Title = titulo, Detail = detalhe },
        });
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Erro inesperado")]
    private static partial void Falhou(ILogger logger, Exception ex);
}

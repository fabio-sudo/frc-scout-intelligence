using FluentValidation;
using FrcScout.Application;
using FrcScout.Domain;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Cosmos;
using System.Net;

namespace FrcScout.Api;

public sealed class ApiExceptionMiddleware(RequestDelegate next, ILogger<ApiExceptionMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (ValidationException ex)
        {
            await WriteAsync(context, StatusCodes.Status400BadRequest, "Falha de validação",
                string.Join(" ", ex.Errors.Select(error => error.ErrorMessage)));
        }
        catch (DomainValidationException ex)
        {
            await WriteAsync(context, StatusCodes.Status400BadRequest, "Regra de negócio inválida", ex.Message);
        }
        catch (CosmosException ex) when (ex.StatusCode == HttpStatusCode.Conflict)
        {
            await WriteAsync(context, StatusCodes.Status409Conflict, "Registro duplicado", "Já existe um registro com os mesmos dados únicos.");
        }
        catch (StatboticsUnavailableException ex)
        {
            logger.LogWarning(ex, "A Statbotics não respondeu à consulta.");
            await WriteAsync(context, StatusCodes.Status503ServiceUnavailable, "Statbotics indisponível", ex.Message);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Erro não tratado na API.");
            await WriteAsync(context, StatusCodes.Status500InternalServerError, "Erro interno", "Não foi possível concluir a operação.");
        }
    }

    private static async Task WriteAsync(HttpContext context, int status, string title, string detail)
    {
        context.Response.StatusCode = status;
        await context.Response.WriteAsJsonAsync(new ProblemDetails { Status = status, Title = title, Detail = detail });
    }
}

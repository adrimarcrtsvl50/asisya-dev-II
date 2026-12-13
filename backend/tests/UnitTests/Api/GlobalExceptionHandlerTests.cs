using Asisya.Api.ErrorHandling;
using Asisya.Application.Common;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace Asisya.UnitTests.Api;

public sealed class GlobalExceptionHandlerTests
{
    private readonly CapturingProblemDetailsService _problems = new();

    private GlobalExceptionHandler Handler(string environmentName)
    {
        var environment = new Mock<IHostEnvironment>();
        environment.SetupGet(host => host.EnvironmentName).Returns(environmentName);
        return new GlobalExceptionHandler(_problems, environment.Object, NullLogger<GlobalExceptionHandler>.Instance);
    }

    [Fact]
    public async Task Unexpected_errors_never_leak_their_message_outside_development()
    {
        var problem = await Reject(new InvalidOperationException("Host=db;Password=secreta"), StatusCodes.Status500InternalServerError);

        problem.Detail.Should().Be("Ocurrió un error inesperado.");
        problem.Status.Should().Be(StatusCodes.Status500InternalServerError);
    }

    [Fact]
    public async Task Unexpected_errors_show_their_message_in_development()
    {
        var problem = await Reject(
            new InvalidOperationException("detalle para depurar"), StatusCodes.Status500InternalServerError, Environments.Development);

        problem.Detail.Should().Be("detalle para depurar");
    }

    [Fact]
    public async Task Business_errors_keep_their_message_and_status()
    {
        var problem = await Reject(new ConflictException("La categoría 'CLOUD' ya existe."), StatusCodes.Status409Conflict);

        problem.Detail.Should().Be("La categoría 'CLOUD' ya existe.");
        _problems.Last!.Exception.Should().BeOfType<ConflictException>();
    }

    [Fact]
    public async Task Validation_errors_include_the_failing_fields()
    {
        var problem = (await Reject(new ValidationFailedException("CategoryId", "La categoría no existe."), StatusCodes.Status400BadRequest))
            .Should().BeOfType<HttpValidationProblemDetails>().Subject;

        problem.Status.Should().Be(StatusCodes.Status400BadRequest);
        problem.Errors.Should().ContainKey("categoryId").WhoseValue.Should().Equal("La categoría no existe.");
    }

    [Fact]
    public async Task A_malformed_request_reported_by_the_server_gets_a_generic_explanation()
    {
        var problem = await Reject(
            new BadHttpRequestException("Request body too large.", StatusCodes.Status413PayloadTooLarge),
            StatusCodes.Status413PayloadTooLarge);

        problem.Detail.Should().Be("La solicitud no es válida.");
    }

    [Fact]
    public async Task Text_the_database_cannot_store_is_a_client_error_without_internal_details()
    {
        var problem = await Reject(new RejectedByDatabaseException("22021"), StatusCodes.Status400BadRequest);

        problem.Detail.Should().Be("La solicitud contiene texto con caracteres que no se pueden guardar ni buscar.");
    }

    [Fact]
    public async Task A_request_cancelled_by_the_client_gets_no_response()
    {
        using var aborted = new CancellationTokenSource();
        await aborted.CancelAsync();
        var httpContext = new DefaultHttpContext { RequestAborted = aborted.Token };

        var handled = await Handler(Environments.Production).TryHandleAsync(
            httpContext, new OperationCanceledException(aborted.Token), CancellationToken.None);

        handled.Should().BeTrue();
        _problems.Last.Should().BeNull();
    }

    private async Task<ProblemDetails> Reject(Exception exception, int status, string? environment = null)
    {
        var httpContext = new DefaultHttpContext();
        (await Handler(environment ?? Environments.Production).TryHandleAsync(httpContext, exception, CancellationToken.None)).Should().BeTrue();
        httpContext.Response.StatusCode.Should().Be(status);
        return _problems.Last!.ProblemDetails;
    }

    private sealed class CapturingProblemDetailsService : IProblemDetailsService
    {
        public ProblemDetailsContext? Last { get; private set; }

        public ValueTask WriteAsync(ProblemDetailsContext context)
        {
            Last = context;
            return ValueTask.CompletedTask;
        }

        public ValueTask<bool> TryWriteAsync(ProblemDetailsContext context)
        {
            Last = context;
            return ValueTask.FromResult(true);
        }
    }
}

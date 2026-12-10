using Asisya.Api.ErrorHandling;
using Asisya.Application.Common;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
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
        var httpContext = new DefaultHttpContext();

        var handled = await Handler(Environments.Production).TryHandleAsync(
            httpContext, new InvalidOperationException("Host=db;Password=secreta"), CancellationToken.None);

        handled.Should().BeTrue();
        httpContext.Response.StatusCode.Should().Be(StatusCodes.Status500InternalServerError);
        _problems.Last!.ProblemDetails.Detail.Should().Be("Ocurrió un error inesperado.");
        _problems.Last.ProblemDetails.Status.Should().Be(StatusCodes.Status500InternalServerError);
    }

    [Fact]
    public async Task Unexpected_errors_show_their_message_in_development()
    {
        await Handler(Environments.Development).TryHandleAsync(
            new DefaultHttpContext(), new InvalidOperationException("detalle para depurar"), CancellationToken.None);

        _problems.Last!.ProblemDetails.Detail.Should().Be("detalle para depurar");
    }

    [Fact]
    public async Task Business_errors_keep_their_message_and_status()
    {
        var httpContext = new DefaultHttpContext();

        await Handler(Environments.Production).TryHandleAsync(
            httpContext, new ConflictException("La categoría 'CLOUD' ya existe."), CancellationToken.None);

        httpContext.Response.StatusCode.Should().Be(StatusCodes.Status409Conflict);
        _problems.Last!.ProblemDetails.Detail.Should().Be("La categoría 'CLOUD' ya existe.");
        _problems.Last.Exception.Should().BeOfType<ConflictException>();
    }

    [Fact]
    public async Task Validation_errors_include_the_failing_fields()
    {
        await Handler(Environments.Production).TryHandleAsync(
            new DefaultHttpContext(), new ValidationFailedException("CategoryId", "La categoría no existe."), CancellationToken.None);

        var problem = _problems.Last!.ProblemDetails.Should().BeOfType<HttpValidationProblemDetails>().Subject;
        problem.Status.Should().Be(StatusCodes.Status400BadRequest);
        problem.Errors.Should().ContainKey("categoryId").WhoseValue.Should().Equal("La categoría no existe.");
    }

    [Fact]
    public async Task A_malformed_request_reported_by_the_server_gets_a_generic_explanation()
    {
        var httpContext = new DefaultHttpContext();

        await Handler(Environments.Production).TryHandleAsync(
            httpContext, new BadHttpRequestException("Request body too large.", StatusCodes.Status413PayloadTooLarge), CancellationToken.None);

        httpContext.Response.StatusCode.Should().Be(StatusCodes.Status413PayloadTooLarge);
        _problems.Last!.ProblemDetails.Detail.Should().Be("La solicitud no es válida.");
    }

    [Fact]
    public async Task Text_the_database_cannot_store_is_a_client_error_without_internal_details()
    {
        var httpContext = new DefaultHttpContext();

        await Handler(Environments.Production).TryHandleAsync(httpContext, new RejectedByDatabaseException("22021"), CancellationToken.None);

        httpContext.Response.StatusCode.Should().Be(StatusCodes.Status400BadRequest);
        _problems.Last!.ProblemDetails.Detail.Should().Be("La solicitud contiene texto con caracteres que no se pueden guardar ni buscar.");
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

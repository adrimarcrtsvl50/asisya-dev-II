using System.Data.Common;
using Asisya.Api.ErrorHandling;
using Asisya.Api.Http;
using Asisya.Api.Middleware;
using Asisya.Application.Common;
using Asisya.Domain.Exceptions;
using FluentAssertions;
using FluentValidation.Results;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Primitives;

namespace Asisya.UnitTests.Api;

public sealed class EntityTagsTests
{
    [Fact]
    public void Version_tag_is_the_quoted_number() =>
        EntityTags.ForVersion(1234).Should().Be("\"1234\"");

    [Fact]
    public void Content_tag_depends_only_on_the_bytes()
    {
        byte[] first = [1, 2, 3];
        byte[] second = [1, 2, 4];

        EntityTags.ForContent(first).Should().Be(EntityTags.ForContent([1, 2, 3])).And.MatchRegex("^\"[0-9a-f]{32}\"$");
        EntityTags.ForContent(first).Should().NotBe(EntityTags.ForContent(second));
    }

    [Theory]
    [InlineData("\"12\"", true)]
    [InlineData("W/\"12\"", true)]
    [InlineData("\"7\", \"12\"", true)]
    [InlineData("*", true)]
    [InlineData("\"13\"", false)]
    [InlineData("", false)]
    public void Matches_compares_weakly_and_understands_lists(string header, bool expected) =>
        EntityTags.Matches(new StringValues(header), "\"12\"").Should().Be(expected);

    [Fact]
    public void ParseVersions_returns_null_when_no_specific_version_is_required()
    {
        EntityTags.ParseVersions(StringValues.Empty).Should().BeNull();
        EntityTags.ParseVersions("*").Should().BeNull();
    }

    [Fact]
    public void ParseVersions_reads_every_recognisable_version()
    {
        EntityTags.ParseVersions("\"5\", W/\"9\"").Should().Equal(5u, 9u);
        EntityTags.ParseVersions(new StringValues(["\"1\"", "\"2\""])).Should().Equal(1u, 2u);
        EntityTags.ParseVersions("\"abc\"").Should().BeEmpty("una etiqueta ilegible no coincide con ninguna versión");
    }
}

public sealed class RequestContentTypeTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("application/json")]
    [InlineData("application/json; charset=utf-8")]
    [InlineData("application/json;charset=UTF-8")]
    [InlineData("application/json; charset=\"utf-8\"")]
    [InlineData("application/json; charset=utf-8; version=1")]
    [InlineData("application/json;")]
    [InlineData("text/plain")]
    [InlineData("multipart/form-data; boundary=x")]
    public void A_well_formed_content_type_in_utf8_goes_on(string? contentType) =>
        RequestContentTypeMiddleware.IsAcceptable(contentType).Should().BeTrue();

    [Theory]
    [InlineData("application/json; charset=utf-16")]
    [InlineData("application/json; charset=latin1")]
    [InlineData("application/json; charset=iso-8859-1")]
    [InlineData("application/json; charset=no-existe")]
    [InlineData("application/json; charset=utf8")]
    [InlineData("application/json;charset=")]
    [InlineData("application/json; version=")]
    [InlineData("application/json; charset=\"utf-8")]
    [InlineData("application/json; charset=\"\"")]
    [InlineData("json")]
    [InlineData("application/")]
    [InlineData("/json")]
    [InlineData("application/json; =utf-8")]
    [InlineData(";;;")]
    public void A_malformed_content_type_or_another_charset_is_not_acceptable(string contentType) =>
        RequestContentTypeMiddleware.IsAcceptable(contentType).Should().BeFalse();

    [Fact]
    public async Task An_unacceptable_content_type_ends_with_415_without_reaching_the_application()
    {
        var reached = false;
        var middleware = new RequestContentTypeMiddleware(_ =>
        {
            reached = true;
            return Task.CompletedTask;
        });
        var rejected = new DefaultHttpContext();
        rejected.Request.ContentType = "application/json;charset=";
        var accepted = new DefaultHttpContext();
        accepted.Request.ContentType = "application/json";

        await middleware.InvokeAsync(rejected);
        reached.Should().BeFalse();
        rejected.Response.StatusCode.Should().Be(StatusCodes.Status415UnsupportedMediaType);

        await middleware.InvokeAsync(accepted);
        reached.Should().BeTrue();
    }
}

public sealed class ErrorHandlingTests
{
    public static TheoryData<Exception, int> Mappings => new()
    {
        { new ValidationFailedException(new ValidationResult()), StatusCodes.Status400BadRequest },
        { new DomainException("regla"), StatusCodes.Status400BadRequest },
        { new UnauthorizedAppException("no"), StatusCodes.Status401Unauthorized },
        { new NotFoundException("no está"), StatusCodes.Status404NotFound },
        { new ConflictException("choque"), StatusCodes.Status409Conflict },
        { new PreconditionFailedException("cambió"), StatusCodes.Status412PreconditionFailed },
        { new BadHttpRequestException("grande", StatusCodes.Status413PayloadTooLarge), StatusCodes.Status413PayloadTooLarge },
        { new RejectedByDatabaseException("22021"), StatusCodes.Status400BadRequest },
        { new RejectedByDatabaseException("22P05"), StatusCodes.Status400BadRequest },
        { new InvalidOperationException("al guardar", new RejectedByDatabaseException("22021")), StatusCodes.Status400BadRequest },
        { new RejectedByDatabaseException("23503"), StatusCodes.Status500InternalServerError },
        { new RejectedByDatabaseException(null), StatusCodes.Status500InternalServerError },
        { new InvalidOperationException("inesperado"), StatusCodes.Status500InternalServerError }
    };

    [Theory]
    [MemberData(nameof(Mappings))]
    public void Each_exception_maps_to_its_status_code(Exception exception, int expected) =>
        GlobalExceptionHandler.StatusFor(exception).Should().Be(expected);

    [Fact]
    public void Problem_details_get_a_spanish_title_a_default_detail_and_tracing_identifiers()
    {
        var httpContext = new DefaultHttpContext();
        httpContext.Request.Path = "/Products/123";
        httpContext.Items[CorrelationIdMiddleware.ItemKey] = "abc-123";
        var problem = new ProblemDetails { Status = StatusCodes.Status404NotFound, Title = "Not Found" };

        ApiProblemDetails.Customize(new ProblemDetailsContext { HttpContext = httpContext, ProblemDetails = problem });

        problem.Title.Should().Be("No encontrado");
        problem.Detail.Should().Be("El recurso no existe.");
        problem.Instance.Should().Be("/Products/123");
        problem.Extensions.Should().ContainKey("traceId");
        problem.Extensions["correlationId"].Should().Be("abc-123");
    }

    [Fact]
    public void Problem_details_show_the_path_as_the_client_requested_it()
    {
        var httpContext = new DefaultHttpContext();
        httpContext.Request.PathBase = "/api";
        httpContext.Request.Path = "/Products/123";
        var problem = new ProblemDetails { Status = StatusCodes.Status404NotFound };

        ApiProblemDetails.Customize(new ProblemDetailsContext { HttpContext = httpContext, ProblemDetails = problem });

        problem.Instance.Should().Be("/api/Products/123");
    }

    [Theory]
    [InlineData(StatusCodes.Status413PayloadTooLarge, "https://tools.ietf.org/html/rfc9110#section-15.5.14")]
    [InlineData(StatusCodes.Status429TooManyRequests, "https://tools.ietf.org/html/rfc6585#section-4")]
    public void Problem_details_get_a_type_for_the_statuses_the_framework_does_not_cover(int status, string expectedType)
    {
        var problem = new ProblemDetails { Status = status };

        ApiProblemDetails.Customize(new ProblemDetailsContext { HttpContext = new DefaultHttpContext(), ProblemDetails = problem });

        problem.Type.Should().Be(expectedType);
    }

    [Fact]
    public void Problem_details_keep_a_type_that_is_already_set()
    {
        var problem = new ProblemDetails { Status = StatusCodes.Status429TooManyRequests, Type = "https://example.test/limite" };

        ApiProblemDetails.Customize(new ProblemDetailsContext { HttpContext = new DefaultHttpContext(), ProblemDetails = problem });

        problem.Type.Should().Be("https://example.test/limite");
    }

    [Fact]
    public void Problem_details_keep_an_explicit_detail_and_take_the_status_from_the_response()
    {
        var httpContext = new DefaultHttpContext();
        httpContext.Response.StatusCode = StatusCodes.Status409Conflict;
        var problem = new ProblemDetails { Detail = "La categoría 'CLOUD' ya existe." };

        ApiProblemDetails.Customize(new ProblemDetailsContext { HttpContext = httpContext, ProblemDetails = problem });

        problem.Status.Should().Be(StatusCodes.Status409Conflict);
        problem.Title.Should().Be("Conflicto");
        problem.Detail.Should().Be("La categoría 'CLOUD' ya existe.");
        problem.Extensions.Should().NotContainKey("correlationId");
    }

    [Fact]
    public void Problem_details_leave_unknown_statuses_untouched()
    {
        var problem = new ProblemDetails { Status = StatusCodes.Status418ImATeapot, Title = "I'm a teapot" };

        ApiProblemDetails.Customize(new ProblemDetailsContext { HttpContext = new DefaultHttpContext(), ProblemDetails = problem });

        problem.Title.Should().Be("I'm a teapot");
        problem.Detail.Should().BeNull();
    }
}

/// <summary>Error de la base con el código SQLSTATE indicado, sin depender de un proveedor concreto.</summary>
internal sealed class RejectedByDatabaseException(string? sqlState) : DbException("invalid byte sequence for encoding \"UTF8\": 0x00")
{
    public override string? SqlState => sqlState;
}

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

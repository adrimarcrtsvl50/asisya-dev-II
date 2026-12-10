using Asisya.Api.Http;
using Asisya.Application.Dtos;
using Asisya.Application.Mapping;
using Asisya.Domain.Entities;
using Asisya.Domain.Enums;
using Asisya.UnitTests.Support;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;

namespace Asisya.UnitTests.Api;

/// <summary>Los enlaces que devuelve la API se pueden seguir tal cual, también cuando se la llama bajo /api.</summary>
public sealed class PathBaseLinksFilterTests
{
    private static readonly Guid CategoryId = Guid.Parse("11111111-2222-3333-4444-555555555555");

    private static CategoryDto Category() =>
        new(CategoryId, "CLOUD", "Servicios", true, "image/svg+xml", $"/Category/{CategoryId}/picture", TestData.Now);

    private static T Run<T>(T result, string pathBase)
        where T : IActionResult
    {
        var httpContext = new DefaultHttpContext();
        httpContext.Request.PathBase = pathBase;
        var context = new ResultExecutingContext(
            new ActionContext(httpContext, new RouteData(), new ActionDescriptor()), [], result, controller: new object());

        var filter = new PathBaseLinksFilter();
        filter.OnResultExecuting(context);
        filter.OnResultExecuted(new ResultExecutedContext(context, [], result, controller: new object()));
        return result;
    }

    [Fact]
    public void Without_a_prefix_nothing_changes()
    {
        var category = Category();

        var result = Run(new CreatedResult($"/Category/{CategoryId}", category), pathBase: string.Empty);

        result.Location.Should().Be($"/Category/{CategoryId}");
        result.Value.Should().BeSameAs(category);
    }

    [Fact]
    public void A_created_resource_points_to_itself_under_the_prefix()
    {
        var result = Run(new CreatedResult($"/Category/{CategoryId}", Category()), "/api");

        result.Location.Should().Be($"/api/Category/{CategoryId}");
        result.Value.Should().BeOfType<CategoryDto>().Which.PictureUrl.Should().Be($"/api/Category/{CategoryId}/picture");
    }

    [Fact]
    public void An_accepted_job_points_to_its_status_under_the_prefix()
    {
        var jobId = Guid.NewGuid();
        var body = new BulkOperationResponseDto("Queued", 10, 0, 0, "postgresql-binary-copy", jobId);

        var result = Run(new AcceptedResult($"/Product/jobs/{jobId}", body), "/api");

        result.Location.Should().Be($"/api/Product/jobs/{jobId}");
        result.Value.Should().BeSameAs(body);
    }

    [Fact]
    public void Every_category_of_a_list_gets_the_prefix()
    {
        IReadOnlyList<CategoryDto> categories = [Category(), Category() with { Name = "SERVIDORES" }];

        var result = Run(new OkObjectResult(categories), "/api");

        result.Value.Should().BeAssignableTo<IEnumerable<CategoryDto>>()
            .Which.Should().OnlyContain(category => category.PictureUrl == $"/api/Category/{CategoryId}/picture");
    }

    [Fact]
    public void A_product_detail_points_to_the_category_picture_under_the_prefix()
    {
        var detail = ProductMapper.ToDetail(TestData.ReadModel(categoryId: CategoryId), picture: null);

        var result = Run(new OkObjectResult(detail), "/api");

        result.Value.Should().BeOfType<ProductDetailDto>()
            .Which.CategoryPictureUrl.Should().Be($"/api/Category/{CategoryId}/picture");
    }

    [Fact]
    public void Results_without_links_are_left_untouched()
    {
        var page = new PagedResultDto<ProductListItemDto> { Items = [], Page = 1, PageSize = 20, TotalCount = 0 };

        Run(new OkObjectResult(page), "/api").Value.Should().BeSameAs(page);
        Run(new NoContentResult(), "/api").Should().BeOfType<NoContentResult>();
        Run(new CreatedResult("https://otro.example/recurso", null), "/api").Location.Should().Be("https://otro.example/recurso");
    }
}

public sealed class BulkJobStatusMappingTests
{
    [Theory]
    [InlineData(BulkJobStatus.Queued, "Queued")]
    [InlineData(BulkJobStatus.Running, "Running")]
    [InlineData(BulkJobStatus.Loaded, "Running")]
    [InlineData(BulkJobStatus.Completed, "Completed")]
    [InlineData(BulkJobStatus.Failed, "Failed")]
    public void A_loaded_job_is_still_running_for_the_client(BulkJobStatus status, string expected)
    {
        var job = BulkJob.Queue(Guid.NewGuid(), 10, null, "admin", TestData.Now);
        typeof(BulkJob).GetProperty(nameof(BulkJob.Status))!.SetValue(job, status);

        BulkJobMapper.ToDto(job).Status.Should().Be(expected);
    }
}

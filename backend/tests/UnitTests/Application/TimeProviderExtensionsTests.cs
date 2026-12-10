using Asisya.Application.Common;
using FluentAssertions;
using Microsoft.Extensions.Time.Testing;

namespace Asisya.UnitTests.Application;

public sealed class TimeProviderExtensionsTests
{
    [Fact]
    public void The_storable_time_drops_what_the_database_cannot_keep()
    {
        var exact = new DateTimeOffset(2026, 12, 10, 13, 47, 7, TimeSpan.Zero).AddTicks(7_120_167);
        var clock = new FakeTimeProvider(exact);

        var storable = clock.GetStorableUtcNow();

        storable.Kind.Should().Be(DateTimeKind.Utc);
        storable.Ticks.Should().Be(exact.UtcTicks - 7, "la base guarda microsegundos: sobran las décimas de microsegundo");
        (storable.Ticks % TimeSpan.TicksPerMicrosecond).Should().Be(0);
    }

    [Fact]
    public void A_time_that_already_fits_is_left_as_it_is()
    {
        var exact = new DateTimeOffset(2026, 12, 10, 13, 47, 7, 712, TimeSpan.Zero);

        new FakeTimeProvider(exact).GetStorableUtcNow().Should().Be(exact.UtcDateTime);
    }
}

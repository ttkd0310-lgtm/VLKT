using System;
using VLKT.Core;
using Xunit;

namespace VLKT.Core.Tests;

public class FormationTimelineTests
{
    [Theory]
    [InlineData(0f, 10f, 0f)]
    [InlineData(0.15f, 10f, 0.15625f)] // Smooth(0.25)
    [InlineData(0.6f, 10f, 1f)]
    [InlineData(5f, 10f, 1f)]
    [InlineData(9.6f, 10f, 0.5f)] // Smooth(0.5) ở giữa pha tắt
    [InlineData(10f, 10f, 0f)]
    [InlineData(11f, 10f, 0f)]
    public void Envelope_rises_holds_and_fades_on_duration(float t, float duration, float expected)
    {
        Assert.Equal(expected, FormationTimeline.Envelope(t, duration), 5);
    }

    [Fact]
    public void Envelope_of_short_formation_still_ends_at_duration()
    {
        Assert.Equal(0.31640625f, FormationTimeline.Envelope(0.3f, 0.6f), 5); // min(Smooth(.5)=.5, Smooth(.375)=.3164)
        Assert.Equal(0f, FormationTimeline.Envelope(0.6f, 0.6f));
    }

    [Theory]
    [InlineData(0f, 0, 0f)]
    [InlineData(0.25f, 0, 0.25f)]
    [InlineData(1f, 1, 0f)]
    [InlineData(9.5f, 9, 0.5f)]
    public void Wave_matches_one_second_damage_interval(float t, int index, float age)
    {
        var (i, a) = FormationTimeline.Wave(t, 1f);
        Assert.Equal(index, i);
        Assert.Equal(age, a, 5);
    }

    [Fact]
    public void Wave_before_start_has_no_index_and_rejects_non_positive_interval()
    {
        Assert.Equal((-1, 0f), FormationTimeline.Wave(-0.1f, 1f));
        Assert.Throws<ArgumentOutOfRangeException>(() => FormationTimeline.Wave(1f, 0f));
    }

    [Fact]
    public void Perimeter_stays_within_jitter_and_is_stable_per_seed()
    {
        const int n = 56;
        const float r = 7.8125f;
        float step = MathF.Tau / n;
        for (int i = 0; i < n; i++)
        {
            var (a, rr) = FormationTimeline.Perimeter(i, n, r, 179);
            Assert.InRange(a, i * step - 0.35f * step, i * step + 0.35f * step);
            Assert.InRange(rr, r - 0.25f, r + 0.25f);
            Assert.Equal((a, rr), FormationTimeline.Perimeter(i, n, r, 179));
        }
        Assert.NotEqual(FormationTimeline.Perimeter(3, n, r, 179), FormationTimeline.Perimeter(3, n, r, 180));
    }

    [Fact]
    public void Perimeter_without_jitter_is_evenly_spaced()
    {
        var (a, rr) = FormationTimeline.Perimeter(14, 56, 7.8125f, 1, angleJitter: 0, radialJitter: 0);
        Assert.Equal(MathF.PI / 2, a, 5);
        Assert.Equal(7.8125f, rr, 5);
        Assert.Throws<ArgumentOutOfRangeException>(() => FormationTimeline.Perimeter(0, 0, 1, 1));
    }
}

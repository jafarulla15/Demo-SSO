using EventManagement.Domain.Events;
using Microsoft.EntityFrameworkCore;

namespace EventManagement.Infrastructure.Persistence;

/// <summary>
/// Inserts deterministic sample events so the infinite-scroll grid has data in Development.
/// Runs only when <c>Database:SeedSampleData</c> is true AND the table is empty. Never enable outside Development.
/// </summary>
public static class DevelopmentDataSeeder
{
    private static readonly string[] Categories = ["Conference", "Workshop", "Meetup", "Webinar", "Training", "Social"];
    private static readonly string[] Topics = ["Angular", ".NET", "Cloud", "Security", "Data", "AI", "DevOps", "UX", "Testing", "Architecture"];
    private static readonly string[] Formats = ["Summit", "Bootcamp", "Night", "Deep Dive", "Clinic", "Forum", "Day", "Lab"];
    private static readonly string[] Venues =
    [
        "Main Hall, Convention Centre", "Room 204, Tech Hub", "Online", "Riverside Hotel Ballroom",
        "Innovation Lab, Building C", "City Library Auditorium", "Harbour Conference Suite", "Rooftop Terrace",
    ];

    public static async Task SeedAsync(AppDbContext db, int count, CancellationToken cancellationToken = default)
    {
        if (await db.Events.IgnoreQueryFilters().AnyAsync(cancellationToken))
        {
            return;
        }

#pragma warning disable CA5394 // Insecure randomness is fine: sample data, fixed seed for repeatability.
        var random = new Random(42);
        var origin = new DateTimeOffset(DateTime.UtcNow.Date, TimeSpan.Zero).AddDays(-180);

        for (var i = 0; i < count; i++)
        {
            var topic = Topics[random.Next(Topics.Length)];
            var format = Formats[random.Next(Formats.Length)];
            var start = origin.AddDays(random.Next(0, 540)).AddHours(8 + random.Next(0, 10));
            var status = start < DateTimeOffset.UtcNow
                ? (random.Next(10) == 0 ? EventStatus.Cancelled : EventStatus.Completed)
                : (random.Next(4) == 0 ? EventStatus.Draft : EventStatus.Published);

            db.Events.Add(Event.Create(
                title: $"{topic} {format} #{i + 1}",
                description: $"A {format.ToLowerInvariant()} about {topic} for practitioners of all levels.",
                category: Categories[random.Next(Categories.Length)],
                venue: Venues[random.Next(Venues.Length)],
                startsAt: start,
                endsAt: start.AddHours(1 + random.Next(0, 8)),
                capacity: random.Next(1, 50) * 10,
                ticketPrice: random.Next(4) == 0 ? 0m : random.Next(5, 300),
                status: status));
        }
#pragma warning restore CA5394

        await db.SaveChangesAsync(cancellationToken);
    }
}

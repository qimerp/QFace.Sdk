using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using QimErp.Shared.Common.Entities;
using QimErp.Shared.Common.Entities.ValueObjects;
using QimErp.Shared.Common.Services.Workflow;
using Xunit;

namespace QimErp.Shared.Common.Tests.Workflow;

public class WorkflowFieldChangeDetectorOwnedValueTests
{
    public static TheoryData<string, Action<Order>, string[]> Edits => new()
    {
        { "amount replaced", o => o.Fee = Money.Of(20, "GHS"), ["Fee"] },
        { "amount replaced with the same amount", o => o.Fee = Money.Of(10, "GHS"), [] },
        { "value cleared", o => o.Delivery = null, ["Delivery"] },
        { "nested value edited", o => o.Delivery!.Contact!.Phone = "2", ["Delivery"] },
        { "nested value cleared", o => o.Delivery!.Contact = null, ["Delivery"] },
        { "line added", o => o.Lines.Add(new OrderLine { Quantity = 1 }), ["Lines"] },
        { "line edited", o => o.Lines[0].Quantity = 9, ["Lines"] },
        { "record a line links to changed", o => o.Lines[0].ProductId = Guid.NewGuid(), ["Lines"] },
        { "line removed", o => o.Lines.RemoveAt(0), ["Lines"] },
        { "tag list changed", o => o.Tags = ["urgent"], ["Tags"] },
        { "linked record changed", o => o.CustomerId = Guid.NewGuid(), ["CustomerId"] },
        { "bookkeeping changed", o => o.WorkflowComments = "Checked", [] },
        { "nothing changed", _ => { }, [] }
    };

    [Theory]
    [MemberData(nameof(Edits))]
    public async Task DetectChangedFields_NamesWhatTheUserChanged(string edit, Action<Order> change, string[] expected)
    {
        var options = new DbContextOptionsBuilder<OrderDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        await using (var setup = new OrderDbContext(options))
        {
            setup.Add(new Order
            {
                Fee = Money.Of(10, "GHS"),
                Delivery = new Delivery { Contact = new Contact { Phone = "1" } },
                Lines = [new OrderLine { Quantity = 2 }],
                Tags = ["normal"]
            });
            await setup.SaveChangesAsync();
        }

        await using var context = new OrderDbContext(options);
        var order = await context.Orders.SingleAsync();
        change(order);
        context.ChangeTracker.DetectChanges();

        string[] withCalculated = expected.Length == 0 ? [] : [.. expected, nameof(Order.TotalQuantity)];
        WorkflowFieldChangeDetector.DetectChangedFields(context.Entry(order), WorkflowFieldChangeDetector.RemovedOwnedValues(context)).Should().BeEquivalentTo(withCalculated, edit);
    }

    public sealed class Order : WorkflowEnabledEntity
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public Money Fee { get; set; } = null!;
        public Delivery? Delivery { get; set; }
        public List<OrderLine> Lines { get; set; } = [];
        public List<string> Tags { get; set; } = [];
        public Guid? CustomerId { get; set; }
        public int TotalQuantity => Lines.Sum(l => l.Quantity);
    }

    public sealed class Customer
    {
        public Guid Id { get; set; }
    }

    public sealed class Delivery
    {
        public string? Note { get; set; }
        public Contact? Contact { get; set; }
    }

    public sealed class Contact
    {
        public string? Phone { get; set; }
    }

    public sealed class OrderLine
    {
        public int Quantity { get; set; }
        public Guid? ProductId { get; set; }
    }

    private sealed class OrderDbContext(DbContextOptions<OrderDbContext> options) : DbContext(options)
    {
        public DbSet<Order> Orders => Set<Order>();

        protected override void OnModelCreating(ModelBuilder modelBuilder) =>
            modelBuilder.Entity<Order>(order =>
            {
                order.Ignore(o => o.CustomFields);
                order.Ignore(o => o.DomainEvents);
                order.OwnsOne(o => o.Fee);
                order.OwnsOne(o => o.Delivery, d => d.OwnsOne(x => x.Contact));
                order.OwnsMany(o => o.Lines, line => line.HasOne<Customer>().WithMany().HasForeignKey(l => l.ProductId));
                order.HasOne<Customer>().WithMany().HasForeignKey(o => o.CustomerId);
            });
    }
}

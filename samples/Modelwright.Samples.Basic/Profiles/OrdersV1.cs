using Modelwright.Compatibility;
using Modelwright.Samples.Basic.Domain;

namespace Modelwright.Samples.Basic.Profiles;

/// <summary>Version 1 of the orders contract. Exposure is opt-in and order is declaration order.</summary>
public class OrdersV1 : ModelProfile
{
    protected override void Configure(ProfileBuilder profile)
    {
        // byte[] travels as Base64 text in this contract.
        profile.MapType<byte[], string>();

        // Published contract: only additive changes are allowed against Contracts/OrdersV1.contract.json.
        profile.Policy(CompatibilityPolicy.AdditiveOnly);

        profile.Model<Order>(m =>
        {
            m.Doc("A customer order.");
            m.Properties(x => x.Id, x => x.OrderNumber, x => x.Status);
            m.Property(x => x.ShippedAt).Doc("When the order left the warehouse.");
            m.Property(x => x.TotalAmount).As("Total").Required();
            m.Properties(x => x.Currency, x => x.Customer, x => x.Lines);
        });

        profile.Model<Customer>(m => m.Properties(x => x.Id, x => x.Name, x => x.Email));

        profile.Model<OrderLine>(m =>
        {
            m.Named("Line");
            m.Properties(x => x.LineNumber, x => x.Sku, x => x.Quantity, x => x.UnitPrice);
        });
    }
}

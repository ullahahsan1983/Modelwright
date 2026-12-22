using Modelwright.Compatibility;
using Modelwright.Samples.Basic.Domain;

namespace Modelwright.Samples.Basic.Profiles;

/// <summary>Version 2 derives from version 1 and declares only its differences.</summary>
public class OrdersV2 : OrdersV1
{
    protected override void Configure(ProfileBuilder profile)
    {
        base.Configure(profile);
        profile.Policy(CompatibilityPolicy.Strict);   // every change needs AcceptBreakingChange(...)

        profile.Model<Order>(m =>
        {
            m.Property(x => x.CreatedAt).After(x => x.OrderNumber);   // inserted at a specific position
            m.Property(x => x.Tags);                                  // appended
            m.Property(x => x.Signature).Obsolete("Use the documents endpoint.");
            m.Computed<int>("LineCount").Doc("Number of lines; computed by the mapping.");
        });

        profile.Model<Customer>(m => m.Remove(x => x.Email));
    }
}

using Moq;
using NUnit.Framework;
using VibraHeka.Application.Catalog.Queries.AdminGetAllSubscriptionPlans;
using VibraHeka.Domain.Catalog.Ports.Out;

namespace VibraHeka.Application.UnitTests.Catalog.Queries.AdminGetAllSubscriptionPlans;

public abstract class GenericGetAllSubscriptionPlansTest
{
    protected Mock<ISubscriptionPlanPort> SubscriptionPlanPortMock = default!;
    protected GetAllSubscriptionPlansQueryHandler Handler = default!;

    [SetUp]
    public virtual void SetUp()
    {
        SubscriptionPlanPortMock = new Mock<ISubscriptionPlanPort>();
        Handler = new GetAllSubscriptionPlansQueryHandler(SubscriptionPlanPortMock.Object);
    }
}

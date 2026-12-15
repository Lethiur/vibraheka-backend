using NUnit.Framework;
using VibraHeka.Application.Users.Queries.AdminGetUserSelectors;

namespace VibraHeka.Application.UnitTests.Users.Queries.AdminGetUserSelectors;

/// <summary>
/// Provides a fresh validator for the administrative user page-size scenarios.
/// </summary>
public abstract class GenericAdminGetUserSelectorsQueryValidatorTest
{
    protected AdminGetUserSelectorsQueryValidator Validator = default!;

    [SetUp]
    public virtual void SetUp()
    {
        Validator = new AdminGetUserSelectorsQueryValidator();
    }
}

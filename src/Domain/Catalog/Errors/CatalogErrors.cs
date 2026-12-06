namespace VibraHeka.Domain.Catalog.Errors;

public static class CatalogErrors
{
    public const string SellableItemNotFound = "CAT-001";
    public const string SellableItemPriceNotFound = "CAT-002";
    public const string FailedToQuerySellableItem = "CAT-003";
    public const string FailedToQuerySellableItemPrice = "CAT-004";
    public const string FailedToCreateProduct = "CAT-005";
    public const string InvalidProductType = "CAT-006";
    public const string SubscriptionPlanNotFound = "CAT-007";
    public const string InvalidProductId = "CAT-008";
    public const string InvalidProductName = "CAT-009";
    public const string InvalidProductDescription = "CAT-010";
    public const string InvalidPrice = "CAT-011";
    public const string InvalidBillingInterval = "CAT-012";
    public const string InvalidCurrency = "CAT-013";
    public const string FailedToQuerySubscriptionPlans = "CAT-014";
    public const string FailedToUpdateProductVisibility = "CAT-015";
    public const string FailedToUpdateProduct = "CAT-016";
    public const string FailedToSaveSubscriptionPlan = "CAT-017";
    public const string BundleNotFound = "CAT-018";
    public const string FailedToQueryBundles = "CAT-019";
    public const string FailedToSaveBundle = "CAT-020";
    public const string InvalidBundleComponents = "CAT-021";
    public const string FailedToCompensateBundleCreation = "CAT-022";
}


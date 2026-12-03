namespace Infrastructure.Rest.Client.Stripe.Models;

public class UpdateProductRequest
{
    public string ExternalProductId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
}

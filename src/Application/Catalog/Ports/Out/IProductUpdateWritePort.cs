using CSharpFunctionalExtensions;

namespace VibraHeka.Application.Catalog.Ports.Out;

public interface IProductUpdateWritePort
{
    Task<Result<Unit>> UpdateProductInGatewayAsync(
        string externalProductId,
        string name,
        string description,
        CancellationToken cancellationToken);
}

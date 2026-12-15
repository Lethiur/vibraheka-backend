using Amazon.DynamoDBv2.Model;

namespace VibraHeka.Infrastructure.Persistence.Repository;

/// <summary>
/// Carries the records and DynamoDB continuation key from one bounded scan operation.
/// </summary>
/// <typeparam name="T">The record type returned by the scan.</typeparam>
public sealed record DynamoScanPage<T>(
    IReadOnlyList<T> Items,
    Dictionary<string, AttributeValue>? LastEvaluatedKey);

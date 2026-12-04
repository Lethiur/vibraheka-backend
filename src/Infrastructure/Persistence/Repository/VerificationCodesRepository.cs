#if DEBUG
using Amazon.DynamoDBv2.DataModel;
using CSharpFunctionalExtensions;
using VibraHeka.Domain.Common.Interfaces.Codes;
using VibraHeka.Domain.Entities;
using VibraHeka.Domain.Exceptions;
using VibraHeka.Infrastructure.Mappers;
using VibraHeka.Infrastructure.Persistence.DynamoDB.Models;

namespace VibraHeka.Infrastructure.Persistence.Repository;

/// <summary>
/// Provides methods to interact with DynamoDB for managing verification codes associated with users.
/// </summary>
public class VerificationCodesRepository(IDynamoDBContext context, VerificationCodeEntityMapper mapper) : ICodeRepository
{

    public async Task<Result<VerificationCodeEntity>> GetCodeFor(string email)
    {
        VerificationCodeDBModel? results = await context.LoadAsync<VerificationCodeDBModel>(email);

        if (results == null)
        {
            return Result.Failure<VerificationCodeEntity>(UserCodeErrors.NoRecordFound);
        }

        return mapper.ToDomain(results);
    }
}
#endif

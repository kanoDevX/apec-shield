using System.Reflection;
using System.Security.Cryptography;
using ApecShield.Domain.Common;
using ApecShield.Infrastructure.Ai;
using ApecShield.Infrastructure.Options;

namespace ApecShield.UnitTests.Ai;

/// <summary>Helpers for AI gateway tests: persisted-looking ids and a pseudonymizer with a random pepper.</summary>
internal static class AiTestData
{
    private static readonly PropertyInfo IdProperty = typeof(Entity).GetProperty(nameof(Entity.Id))!;

    /// <summary>Gives an entity the random id the persistence layer would assign.</summary>
    public static T WithId<T>(T entity)
        where T : Entity
    {
        IdProperty.SetValue(entity, Guid.NewGuid());
        return entity;
    }

    public static AiServiceOptions Options() => new()
    {
        BaseUrl = "http://ai-service:8000",
        InboundSecret = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)),
        CallbackSecret = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)),
        PseudonymPepper = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)),
    };

    public static HmacPseudonymizer Pseudonymizer(string? pepper = null)
    {
        var options = Options();
        if (pepper is not null)
        {
            options.PseudonymPepper = pepper;
        }

        return new HmacPseudonymizer(Microsoft.Extensions.Options.Options.Create(options));
    }
}

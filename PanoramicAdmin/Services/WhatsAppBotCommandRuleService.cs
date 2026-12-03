using Microsoft.EntityFrameworkCore;

namespace PanoramicAdmin.Services;

public sealed class WhatsAppBotCommandRuleService(IDbContextFactory<AppDbContext> dbContextFactory)
{
    public async Task<IReadOnlyList<WhatsAppBotCommandRule>> GetActiveRulesAsync(
        CancellationToken cancellationToken)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        return await db.MasterBots.AsNoTracking()
            .Where(rule => rule.Active)
            .OrderBy(rule => rule.Id)
            .Select(rule => new WhatsAppBotCommandRule(
                rule.BotKey,
                rule.TriggerWords,
                rule.FilterValue))
            .ToListAsync(cancellationToken);
    }
}

public sealed record WhatsAppBotCommandRule(string BotKey, string TriggerWords, string FilterValue);

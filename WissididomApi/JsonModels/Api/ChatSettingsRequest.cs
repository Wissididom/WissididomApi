using System.ComponentModel.DataAnnotations;
using WissididomApi.Logic;

namespace WissididomApi.JsonModels.Api;

public class ChatSettingsRequest : IValidatableObject
{
    public string? BroadcasterId { get; init; }
    public string? BroadcasterLogin { get; init; }

    public string? ModeratorId { get; init; }
    public string? ModeratorLogin { get; init; }

    public string? NormalizedBroadcasterLogin => TwitchName.Normalize(BroadcasterLogin);
    public string? NormalizedModeratorLogin => TwitchName.Normalize(ModeratorLogin);

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        // Broadcaster: exactly one required
        if (string.IsNullOrWhiteSpace(BroadcasterId) ==
            string.IsNullOrWhiteSpace(BroadcasterLogin))
        {
            yield return new ValidationResult(
                "Exactly one of BroadcasterId or BroadcasterLogin must be provided.",
                [nameof(BroadcasterId), nameof(BroadcasterLogin)]);
        }

        // Moderator: optional but mutually exclusive if provided
        if (!string.IsNullOrWhiteSpace(ModeratorId) &&
            !string.IsNullOrWhiteSpace(ModeratorLogin))
        {
            yield return new ValidationResult(
                "ModeratorId and ModeratorLogin are mutually exclusive.",
                [nameof(ModeratorId), nameof(ModeratorLogin)]);
        }

        if (!string.IsNullOrWhiteSpace(BroadcasterId) && !TwitchName.IsValidId(BroadcasterId))
            yield return new ValidationResult("BroadcasterId must be numeric.", [nameof(BroadcasterId)]);
        if (!string.IsNullOrWhiteSpace(ModeratorId) && !TwitchName.IsValidId(ModeratorId))
            yield return new ValidationResult("ModeratorId must be numeric.", [nameof(ModeratorId)]);
        if (!string.IsNullOrWhiteSpace(BroadcasterLogin) && !TwitchName.IsValidLogin(NormalizedBroadcasterLogin))
            yield return new ValidationResult("BroadcasterLogin is not a valid Twitch login.", [nameof(BroadcasterLogin)]);
        if (!string.IsNullOrWhiteSpace(ModeratorLogin) && !TwitchName.IsValidLogin(NormalizedModeratorLogin))
            yield return new ValidationResult("ModeratorLogin is not a valid Twitch login.", [nameof(ModeratorLogin)]);
    }
}

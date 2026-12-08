using TourneyHub.ServiceDefaults;

namespace TourneyHub.Identity.Api.Domain;

/// <summary>Правила смены ролей. Чистая функция — тестируется без БД и HTTP.</summary>
public static class RoleChangeRules
{
    /// <returns>Текст ошибки или null, если изменение допустимо.</returns>
    public static string? Validate(Guid callerId, Guid targetUserId, IReadOnlyCollection<string> newRoles)
    {
        if (newRoles.Count == 0)
        {
            return "Нужна хотя бы одна роль.";
        }

        var unknown = newRoles.Except(AppRoles.All).ToList();
        if (unknown.Count > 0)
        {
            return $"Неизвестные роли: {string.Join(", ", unknown)}.";
        }

        // Защита от ситуации, когда в системе не остаётся ни одного администратора
        if (callerId == targetUserId && !newRoles.Contains(AppRoles.Admin))
        {
            return "Нельзя снять роль Admin с самого себя.";
        }

        return null;
    }
}
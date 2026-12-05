namespace ApecShield.Application.Common.Notifications;

/// <summary>Who receives a notification; resolved when it is delivered, so the list is current.</summary>
public enum NotificationAudience
{
    /// <summary>Exactly <see cref="NotificationMessage.UserIds"/>.</summary>
    Users = 0,

    /// <summary>The owner and collaborators of the module of the test in payload <c>testId</c>.</summary>
    TeachersOfTest = 1,

    /// <summary>The students enrolled in the module in payload <c>moduleId</c>.</summary>
    StudentsOfModule = 2,
}

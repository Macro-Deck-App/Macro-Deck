using MacroDeckHost.Application.Services;
using Mediator;

namespace MacroDeckHost.Application.Events;

public sealed record AppearanceChangedNotification(AppearanceSettings Appearance) : INotification;

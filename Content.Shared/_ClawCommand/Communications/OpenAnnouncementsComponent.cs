// SPDX-License-Identifier: AGPL-3.0-or-later

namespace Content.Shared._ClawCommand.Communications;

/// <summary>
/// Claw Command - on a station communications console: anyone carrying an ID with any access at all can make
/// announcements. Alert levels, broadcasts and the emergency shuttle still need the console's own access.
/// Ignored on global consoles (CentComm, syndicate, wizard), which keep their access rules.
/// </summary>
[RegisterComponent]
public sealed partial class OpenAnnouncementsComponent : Component;

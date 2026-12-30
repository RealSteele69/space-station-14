// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared._ClawCommand.Bank;

namespace Content.Client._ClawCommand.Bank;

/// <summary>
/// Client side of personal bank accounts; the server does all the money handling.
/// </summary>
public sealed partial class BankSystem : SharedBankSystem;

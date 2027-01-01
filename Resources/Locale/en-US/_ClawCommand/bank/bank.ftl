## Personal bank ATMs

bank-atm-menu-title = Bank ATM
bank-atm-menu-balance-label = Balance:
bank-atm-menu-no-bank = No account
bank-atm-menu-amount-placeholder = Amount to withdraw
bank-atm-menu-withdraw-button = Withdraw
bank-atm-menu-deposit-label = Cash inserted:
bank-atm-menu-no-deposit = None
bank-atm-menu-cash-error = Not accepted
bank-atm-menu-deposit-button = Deposit
bank-atm-menu-withdraw-successful = Cash withdrawn.
bank-atm-menu-deposit-successful = Cash deposited.
bank-atm-menu-deposit-taxed = Deposited {$amount}. Claw tax: {$tax}.
bank-atm-menu-transaction-denied = Transaction denied.
bank-atm-menu-wrong-cash = This ATM doesn't take that.
bank-insufficient-funds = Not enough money in your account.
bank-atm-menu-insert-cash = Put cash in the slot first.
bank-atm-menu-withdraw-only = This ATM only pays out.
bank-atm-menu-allowance-label = Deposit limit left this round:
bank-atm-menu-request-button = Request staff approval
bank-atm-menu-over-cap-hint = This is over your deposit limit. Say how you got the cash and staff can approve it. The bank keeps the cash until they decide.
bank-atm-menu-credit-label = Staff-approved, kept until used:
bank-atm-menu-reason-placeholder = How did you get this cash? (required)
bank-atm-menu-reason-hint = Staff read this before deciding. Be specific: what, where, from whom. At least 10 characters.
bank-atm-menu-request-pending = Your request is waiting for staff.
bank-atm-over-cap = That is over your deposit limit ({$allowance} left). You can ask staff to approve the rest, with a reason.
bank-atm-request-sent = Request sent. What fit in your limit is deposited; the bank holds the rest until staff decide, and you'll be told when they do.
bank-atm-request-already-pending = You already have a request waiting for staff.
bank-atm-request-reason-short = Explain how you got the cash first, in at least 10 characters.
bank-atm-request-failed = Your request could not be saved. Try again in a moment.
bank-atm-request-too-soon = Wait a little before sending another request.
bank-atm-request-not-needed = That fits in your deposit limit: just deposit it.

## Deposit approval requests

bank-deposit-request-admin-alert = ATM deposit request #{$id}: {$player} ({$character}) wants to deposit {$amount} over the limit at {$where}. Deposited this round: {$deposited}. Reason given: "{$reason}". The bank is holding the cash. Use bankapprove {$id} (paid into their account) or bankdeny {$id} (handed back if they're still in that round).
bank-deposit-request-approved = Staff approved your request to deposit {$amount} more. It stays with you until you use it. {$note}
bank-deposit-request-denied = Staff denied your request to deposit {$amount} more. {$note}
bank-deposit-request-late-approved = While you were away, {$staff} approved your ATM deposit request #{$id}: you may deposit {$amount} more. It stays with you until you use it. {$note}
bank-deposit-request-late-denied = While you were away, {$staff} denied your ATM deposit request #{$id} ({$amount}). Cash the bank was holding for it is gone, like any cash after its round. {$note}
bank-deposit-request-still-waiting = Your ATM deposit request #{$id} ({$amount}) is still waiting for staff.
bank-deposit-request-still-waiting-held = Your ATM deposit request #{$id} is still waiting for staff. The bank is holding the {$amount} for it.
bank-deposit-request-approved-paid = Staff approved your deposit request: the {$amount} the bank was holding is now in your account. {$note}
bank-deposit-request-approved-paid-taxed = Staff approved your deposit request: {$paid} of the {$amount} the bank was holding is now in your account ({$tax} Claw tax). {$note}
bank-deposit-request-denied-returned = Staff denied your deposit request. The {$amount} the bank was holding has been handed back to you. {$note}
bank-deposit-request-denied-lost = Staff denied your deposit request for {$amount}. The cash the bank was holding is gone: cash doesn't outlast the round it was found in. {$note}
bank-deposit-request-late-approved-paid = While you were away, {$staff} approved your ATM deposit request #{$id}: the {$amount} the bank was holding is now in your account. {$note}
bank-deposit-request-credit = Staff have approved {$amount} of ATM deposits for you that you haven't used yet. It doesn't expire.
bank-deposit-request-waiting = {$count} ATM deposit request(s) are still waiting for staff, oldest #{$id} from {$player}. Use bankrequests to see them.
bank-deposit-request-discord-title = ATM deposit request #{$id}
bank-deposit-request-discord-body = Player: **{$player}**
    Over the limit: **{$amount}**
    Deposited this round: {$deposited}
    Where: {$where}
    How they got it: **{$reason}**
    The bank is holding the cash until you decide.
    Approve in game with `bankapprove {$id}`, or deny with `bankdeny {$id}`.
bank-deposit-request-discord-approved = ATM deposit request #{$id} approved
bank-deposit-request-discord-denied = ATM deposit request #{$id} denied
bank-deposit-request-discord-decision = Player: **{$player}**
    Amount: **{$amount}**
    How they got it: **{$reason}**
    By: {$staff}
    { $note }

## Admin money actions, sent to staff's Discord
# Discord posts name accounts only, never characters; in-game alerts show both.
bank-discord-account = [account {$account}]
bank-discord-unknown-account = an offline player

bank-admin-adjust-alert = {$admin} adjusted the bank balance of {$player} by {$delta}; it is now {$balance}.
bank-admin-cash-spawn-alert = {$admin} ({$character}) spawned {$amount} in cash, or something holding it ({$bills}) at {$where}.
bank-admin-cash-vv-alert = {$admin} ({$character}) edited spesos with view variables: {$entity} {$edit}, {$before} to {$after}.
bank-admin-adjust-title = Admin adjusted a bank balance
bank-admin-adjust-body = Admin: **{$admin}**
    Player: **{$player}**
    Change: **{$delta}**, balance now {$balance}
    Round: {$round}
bank-admin-cash-spawn-title = Admin spawned spesos (loose or inside something)
bank-admin-cash-spawn-body = Admin: **{$admin}**
    Spawned: **{$amount}** as {$bills}
    Where: {$where}
    Round: {$round}
bank-admin-cash-vv-title = Admin edited spesos with view variables
bank-admin-cash-vv-body = Admin: **{$admin}**
    Spesos: {$entity}
    Edit: {$edit}
    Amount: {$before} to **{$after}**
    Round: {$round}

## Staff actions that touch money: refused when they'd change what money is worth, reported otherwise.

bank-admin-money-refused-self = That's locked: nobody can change money values (cash, prices, job pay, bank accounts, ATMs, cargo consoles, bounties, the trade station, shipyard prices and deeds, the bank/cargo/shipyard settings) in game. Staff have been told.
bank-admin-money-upload = prototype upload touching money: {$what}
bank-admin-money-cash-source = spawned {$count}x {$what}, which can produce spesos later (a present, fill or spawner)
bank-admin-money-refused = BLOCKED attempt: {$what}
bank-admin-money-vv = view variables edit: {$what}
bank-admin-money-command = command: {$what}
bank-admin-money-cvar = setting {$cvar} changed to {$value}
bank-admin-money-alert = {$admin} ({$character}) touched money: {$actions}
bank-admin-money-title = Staff action touching money
bank-admin-money-body = Admin: **{$admin}**
    What:
    {$actions}
    Round: {$round}

## Admin menu: bank approvals tab

admin-menu-bank-tab = Economy
admin-menu-bank-tab-count = Economy ({$count} waiting)
bank-admin-tab-title = ATM deposit requests waiting for staff
bank-admin-tab-hint = Players ask when cash they found is over their per-round deposit limit. Read how they say they got it, then approve or reject. Requests stay here until decided, across rounds.
bank-admin-tab-refresh = Refresh
bank-admin-tab-none = No requests are waiting.
bank-admin-tab-who = #{$id}  {$player} ({$character})
bank-admin-tab-amount = wants to deposit {$amount} over the limit
bank-admin-tab-meta = {$where}  |  round {$round}  |  waiting {$age}  |  already banked {$deposited} that round
bank-admin-tab-reason = Reason: {$reason}
bank-admin-tab-note-placeholder = Note for the player (optional)
bank-admin-tab-approve = Approve
bank-admin-tab-reject = Reject
bank-admin-tab-unspent-title = Approved, not deposited yet (stays with the player until used)
bank-admin-tab-unspent-line = #{$id}  {$player} ({$character}): {$left} of {$amount} left. Reason: {$reason}
bank-admin-tab-age-now = just now
bank-admin-tab-age-minutes = {$count} min
bank-admin-tab-age-hours = {$count} h
bank-admin-tab-age-days = {$count} d

## Job pay

bank-pay-notify-header = Payroll
bank-pay-notify = You were paid {$pay} for {$minutes} minutes of work as {$job}. Balance: {$balance}.
bank-pay-notify-taxed = You were paid {$pay} for {$minutes} minutes of work as {$job} (after {$tax} Claw tax). Balance: {$balance}.

## Admin commands

cmd-bankbalance-desc = Shows a player's personal bank balance and this round's ATM deposits.
cmd-bankbalance-help = Usage: bankbalance <username or user id>
cmd-bankbalance-no-player = No player called {$name}.
cmd-bankbalance-offline = {$name} is not online, so their balance isn't loaded.
cmd-bankbalance-line = {$name}: {$balance}. Deposited this round: {$deposited}, can deposit now: {$allowance} (of which {$credit} staff-approved and unused).

cmd-bankadjust-desc = Adds money to (or, negative, takes it from) an online player's account.
cmd-bankadjust-help = Usage: bankadjust <username or user id> <amount>
cmd-bankadjust-failed = That player's account isn't loaded. Are they online?
cmd-bankadjust-done = {$name} now has {$balance}.

cmd-bankrequests-desc = Lists ATM deposit requests waiting for staff (they stay until decided, across rounds), and approvals not used up yet.
cmd-bankrequests-help = Usage: bankrequests
cmd-bankrequests-line = #{$id} {$player} ({$character}), round {$round}: {$amount} over the limit at {$where}, deposited {$deposited} that round. Reason: {$reason}
cmd-bankrequests-unspent = Approved #{$id} {$player}: {$left} of {$amount} not deposited yet. Reason: {$reason}
cmd-bankrequests-none = No deposit requests are waiting.

cmd-bankapprove-desc = Approves an ATM deposit request: the player may deposit that much more, whenever they get to it.
cmd-bankapprove-help = Usage: bankapprove <request id> [note to the player]
cmd-bankapprove-done = Approved request #{$id}: {$player} may deposit {$amount} more. It stays with them until used.
cmd-bankdeny-desc = Denies an ATM deposit request.
cmd-bankdeny-help = Usage: bankdeny <request id> [reason for the player]
cmd-bankdeny-done = Denied request #{$id} from {$player} ({$amount}).
cmd-bankdecision-unknown = There is no waiting request #{$id}.
cmd-bankdecision-id-hint = <request id>
cmd-bankdecision-note-hint = [note]

## Lobby

bank-lobby-balance = Bank balance: {$balance}
bank-lobby-balance-unknown = Bank balance: loading...

## Economy tab of the admin menu (F7): deposit approvals and every player's balance and ships

economy-tab-view-approvals = Deposit approvals
economy-tab-view-approvals-count = Deposit approvals ({$count} waiting)
economy-tab-view-players = Players & ships

economy-panel-search = Search player, character, ship, model or account id...
economy-panel-online-only = Online only
economy-panel-loading = Reading accounts and ships...
economy-panel-hint = Click a column to rank by it (again to flip). Click a player to open their ships. Ship resale is what the shipyard would pay for them (half of what was paid, less damage; free and registered ships sell for nothing). Worth is the bank balance plus ship resale.
economy-panel-summary = {$players} players · {$balance} in banks · {$ships} ships, resale {$value} · worth {$worth}
economy-panel-col-rank = #
economy-panel-col-player = Player
economy-panel-col-character = Playing
economy-panel-col-balance = Bank
economy-panel-col-resale = Ship resale
economy-panel-col-worth = Worth
economy-panel-col-seen = Last seen
economy-panel-sort-down = {$text} ▼
economy-panel-sort-up = {$text} ▲
economy-panel-sort-tooltip = Rank by this column; click again to flip.
economy-panel-no-account = no account
economy-panel-no-character = (no body)
economy-panel-online = online now
economy-panel-ships-only = With ships only
economy-panel-collapse-all = Close all
economy-panel-top-models = Most owned models: {$models}
economy-panel-col-fleet = Fleet
economy-panel-show-more = Showing {$shown} of {$total}. Show {$page} more
economy-panel-no-ships = no ships
economy-panel-fleet = {$count} · {$models}
economy-panel-fleet-tooltip = {$models}
economy-panel-row-expand = Click to see each ship
economy-panel-row-collapse = Click to close
economy-panel-ship-col-name = Ship
economy-panel-ship-col-model = Model
economy-panel-ship-col-where = Where
economy-panel-ship-col-resale = Resale
economy-panel-ship-no-resale = nothing (free or registered)
economy-panel-ship-no-resale-paid = nothing (hull gone)
economy-panel-ship-no-resale-paid-tooltip = Paid for, but the ship's structure is gone, so it sells for nothing.
economy-panel-ship-no-resale-registered = none (custom build)
economy-panel-ship-no-resale-registered-tooltip = Built and registered by the player, not bought: the shipyard doesn't buy it.
economy-panel-ship-no-resale-free = none (free ship)
economy-panel-ship-no-resale-free-tooltip = A shipyard model given for free (a voucher), not bought: the shipyard doesn't buy it.
economy-panel-ship-no-resale-unrecorded = no price on record
economy-panel-ship-no-resale-unrecorded-tooltip = No purchase price was kept for this ship (it was saved before prices were recorded), so the shipyard won't buy it. It may well have been paid for.
economy-panel-ship-no-resale-unrecorded-list = No purchase price was kept for this ship (it was saved before prices were recorded), so the shipyard won't buy it. It may well have been paid for: the model lists at {$price} today. That is only a hint, not what it sells for.
economy-panel-unpriced-tooltip = {$count ->
    [one] 1 ship has no resale
   *[other] {$count} ships have no resale
} (free, registered or hull gone); {$unrecorded} with no price on record. Open the row to see why.
economy-panel-appraised-tooltip = Appraised at {$value} at list prices (what bringing it out costs is based on this). Not what it sells for.
economy-panel-ship-in-round = in the round
economy-panel-ship-saved = saved {$date}
economy-panel-model-count = {$model} ×{$count}
economy-panel-model-more = +{$count} more
economy-panel-model-custom = custom build
economy-panel-model-unknown = unknown model
economy-panel-model-guessed = {$model} (by name)
economy-panel-model-guessed-tooltip = Bought before models were recorded: worked out from the ship name.

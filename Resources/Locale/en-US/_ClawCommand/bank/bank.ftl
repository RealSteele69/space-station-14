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
bank-atm-menu-transaction-denied = Transaction denied.
bank-atm-menu-wrong-cash = This ATM doesn't take that.
bank-insufficient-funds = Not enough money in your account.
bank-atm-menu-insert-cash = Put cash in the slot first.
bank-atm-menu-withdraw-only = This ATM only pays out.
bank-atm-menu-allowance-label = Deposit limit left this round:
bank-atm-menu-request-button = Request staff approval
bank-atm-menu-over-cap-hint = This is over your deposit limit. Say how you got the cash and staff can approve it.
bank-atm-menu-credit-label = Staff-approved, kept until used:
bank-atm-menu-reason-placeholder = How did you get this cash? (required)
bank-atm-menu-reason-hint = Staff read this before deciding. Be specific: what, where, from whom. At least 10 characters.
bank-atm-menu-request-pending = Your request is waiting for staff.
bank-atm-over-cap = That is over your deposit limit ({$allowance} left). You can ask staff to approve the rest, with a reason.
bank-atm-request-sent = Request sent. Staff will look at it; you'll be told when they decide.
bank-atm-request-already-pending = You already have a request waiting for staff.
bank-atm-request-reason-short = Explain how you got the cash first, in at least 10 characters.
bank-atm-request-failed = Your request could not be saved. Try again in a moment.
bank-atm-request-too-soon = Wait a little before sending another request.
bank-atm-request-not-needed = That fits in your deposit limit: just deposit it.

## Deposit approval requests

bank-deposit-request-admin-alert = ATM deposit request #{$id}: {$player} ({$character}) wants to deposit {$amount} over the limit at {$where}. Deposited this round: {$deposited}. Reason given: "{$reason}". Use bankapprove {$id} or bankdeny {$id}.
bank-deposit-request-approved = Staff approved your request to deposit {$amount} more. It stays with you until you use it. {$note}
bank-deposit-request-denied = Staff denied your request to deposit {$amount} more. {$note}
bank-deposit-request-late-approved = While you were away, {$staff} approved your ATM deposit request #{$id}: you may deposit {$amount} more. It stays with you until you use it. {$note}
bank-deposit-request-late-denied = While you were away, {$staff} denied your ATM deposit request #{$id} ({$amount}). {$note}
bank-deposit-request-still-waiting = Your ATM deposit request #{$id} ({$amount}) is still waiting for staff.
bank-deposit-request-credit = Staff have approved {$amount} of ATM deposits for you that you haven't used yet. It doesn't expire.
bank-deposit-request-waiting = {$count} ATM deposit request(s) are still waiting for staff, oldest #{$id} from {$player}. Use bankrequests to see them.
bank-deposit-request-discord-title = ATM deposit request #{$id}
bank-deposit-request-discord-body = Player: **{$player}**
    Character: **{$character}**
    Over the limit: **{$amount}**
    Deposited this round: {$deposited}
    Where: {$where}
    How they got it: **{$reason}**
    Approve in game with `bankapprove {$id}`, or deny with `bankdeny {$id}`.
bank-deposit-request-discord-approved = ATM deposit request #{$id} approved
bank-deposit-request-discord-denied = ATM deposit request #{$id} denied
bank-deposit-request-discord-decision = Player: **{$player}**
    Amount: **{$amount}**
    How they got it: **{$reason}**
    By: {$staff}
    { $note }

## Admin money actions, sent to staff's Discord

bank-admin-adjust-alert = {$admin} adjusted the bank balance of {$player} by {$delta}; it is now {$balance}.
bank-admin-cash-spawn-alert = {$admin} ({$character}) spawned {$amount} in cash, or something holding it ({$bills}) at {$where}.
bank-admin-cash-vv-alert = {$admin} ({$character}) edited spesos with view variables: {$entity} {$edit}, {$before} to {$after}.
bank-admin-adjust-title = Admin adjusted a bank balance
bank-admin-adjust-body = Admin: **{$admin}**
    Player: **{$player}**
    Change: **{$delta}**, balance now {$balance}
    Round: {$round}
bank-admin-cash-spawn-title = Admin spawned spesos (loose or inside something)
bank-admin-cash-spawn-body = Admin: **{$admin}** ({$character})
    Spawned: **{$amount}** as {$bills}
    Where: {$where}
    Round: {$round}
bank-admin-cash-vv-title = Admin edited spesos with view variables
bank-admin-cash-vv-body = Admin: **{$admin}** ({$character})
    Spesos: {$entity}
    Edit: {$edit}
    Amount: {$before} to **{$after}**
    Round: {$round}

## Staff actions that touch money: refused when they'd change what money is worth, reported otherwise.

bank-admin-money-refused-self = That's locked: nobody can change money values (shipyard prices, deeds, ATMs, what sells at cargo) through view variables or components. Staff have been told.
bank-admin-money-refused = BLOCKED attempt: {$what}
bank-admin-money-vv = view variables edit: {$what}
bank-admin-money-command = command: {$what}
bank-admin-money-cvar = setting {$cvar} changed to {$value}
bank-admin-money-alert = {$admin} ({$character}) touched money: {$actions}
bank-admin-money-title = Staff action touching money
bank-admin-money-body = Admin: **{$admin}** ({$character})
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

economy-panel-search = Search player, character, ship or account id...
economy-panel-online-only = Online only
economy-panel-loading = Reading accounts and ships...
economy-panel-hint = Click a column to rank by it (again to flip). Worth is the bank balance plus what their ships are appraised at. Resale is the most the shipyard would pay for their ships (half of what was paid, undamaged). Green names are online; hover ships for their names.
economy-panel-summary = {$players} players · {$balance} in banks · {$ships} ships worth {$value} · total {$worth}
economy-panel-col-rank = #
economy-panel-col-player = Player
economy-panel-col-character = Playing
economy-panel-col-balance = Bank
economy-panel-col-ships = Ships
economy-panel-col-ship-value = Ship value
economy-panel-col-resale = Resale
economy-panel-col-worth = Worth
economy-panel-col-seen = Last seen
economy-panel-sort-down = {$text} ▼
economy-panel-sort-up = {$text} ▲
economy-panel-sort-tooltip = Rank by this column; click again to flip.
economy-panel-no-account = no account
economy-panel-no-character = (no body)
economy-panel-online = online now
economy-panel-ship-live = {$name} (in the round)

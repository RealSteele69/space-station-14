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
bank-atm-menu-over-cap-hint = This is over your deposit limit for this round. Staff can approve more.
bank-atm-menu-request-pending = Your request is waiting for staff.
bank-atm-over-cap = That is over your deposit limit for this round ({$allowance} left). You can request staff approval for the rest.
bank-atm-request-sent = Request sent. Staff will look at it; you'll be told when they decide.
bank-atm-request-already-pending = You already have a request waiting for staff.
bank-atm-request-too-soon = Wait a little before sending another request.
bank-atm-request-not-needed = That fits in your deposit limit: just deposit it.

## Deposit approval requests

bank-deposit-request-admin-alert = ATM deposit request #{$id}: {$player} ({$character}) wants to deposit {$amount} over the limit at {$where}. Deposited this round: {$deposited}. Use bankapprove {$id} or bankdeny {$id}.
bank-deposit-request-approved = Staff approved depositing {$amount} more this round. {$note}
bank-deposit-request-denied = Staff denied your request to deposit {$amount} more. {$note}
bank-deposit-request-discord-title = ATM deposit request #{$id}
bank-deposit-request-discord-body = Player: **{$player}**
    Character: **{$character}**
    Over the limit: **{$amount}**
    Deposited this round: {$deposited}
    Where: {$where}
    Approve in game with `bankapprove {$id}`, or deny with `bankdeny {$id}`.
bank-deposit-request-discord-approved = ATM deposit request #{$id} approved
bank-deposit-request-discord-denied = ATM deposit request #{$id} denied
bank-deposit-request-discord-decision = Player: **{$player}**
    Amount: **{$amount}**
    By: {$staff}
    { $note }

## Job pay

bank-pay-notify-header = Payroll
bank-pay-notify = You were paid {$pay} for {$minutes} minutes of work as {$job}. Balance: {$balance}.

## Admin commands

cmd-bankbalance-desc = Shows a player's personal bank balance and this round's ATM deposits.
cmd-bankbalance-help = Usage: bankbalance <username or user id>
cmd-bankbalance-no-player = No player called {$name}.
cmd-bankbalance-offline = {$name} is not online, so their balance isn't loaded.
cmd-bankbalance-line = {$name}: {$balance}. Deposited this round: {$deposited}, deposit limit left: {$allowance}.

cmd-bankadjust-desc = Adds money to (or, negative, takes it from) an online player's account.
cmd-bankadjust-help = Usage: bankadjust <username or user id> <amount>
cmd-bankadjust-failed = That player's account isn't loaded. Are they online?
cmd-bankadjust-done = {$name} now has {$balance}.

cmd-bankrequests-desc = Lists ATM deposit requests waiting for staff.
cmd-bankrequests-help = Usage: bankrequests
cmd-bankrequests-line = #{$id} {$player} ({$character}): {$amount} over the limit at {$where}, deposited {$deposited} this round.
cmd-bankrequests-none = No deposit requests are waiting.

cmd-bankapprove-desc = Approves an ATM deposit request, raising that player's deposit limit for this round.
cmd-bankapprove-help = Usage: bankapprove <request id> [note to the player]
cmd-bankapprove-done = Approved request #{$id}: {$player} may deposit {$amount} more this round.
cmd-bankdeny-desc = Denies an ATM deposit request.
cmd-bankdeny-help = Usage: bankdeny <request id> [reason for the player]
cmd-bankdeny-done = Denied request #{$id} from {$player} ({$amount}).
cmd-bankdecision-unknown = There is no waiting request #{$id}.
cmd-bankdecision-id-hint = <request id>
cmd-bankdecision-note-hint = [note]

## Lobby

bank-lobby-balance = Bank balance: {$balance}
bank-lobby-balance-unknown = Bank balance: loading...

## Crew vote on an ERT request from a communications console

ert-vote-title = Call an Emergency Response Team?
ert-vote-initiator = {$requester} (communications console)
ert-vote-option-yes = Yes, send the ERT
ert-vote-option-no = No
ert-vote-already-running = A vote on an ERT request is already running.
ert-vote-passed = The crew voted to call an Emergency Response Team ({$yes} yes, {$no} no). Central Command is sending a team: ghosts can join it from the ghost role menu.
ert-vote-failed = The request for an Emergency Response Team was voted down ({$yes} yes, {$no} no).
ert-vote-cancelled = The vote on the Emergency Response Team request was cancelled by staff.
ert-vote-dispatch-failed = The crew voted for an Emergency Response Team, but there is no station to send it to.
ert-vote-admin-alert = {$sender} requested an ERT from a communications console; a 30 second vote for everyone has started. Use 'cancelert' to stop it.

## Staff command

cmd-cancelert-desc = Cancels the running crew vote on an ERT request.
cmd-cancelert-help = Usage: cancelert
cmd-cancelert-no-permission = Only moderators and admins can cancel an ERT vote.
cmd-cancelert-no-vote = No ERT request vote is running.
cmd-cancelert-done = ERT request vote cancelled.

## Shown to ERT members when they take the role

# One line on purpose: a Fluent continuation line may not start with "[" (it would be read as a variant key).
ert-greeting-gear-up = [color=yellow][bold]Gear up first:[/bold] visit the CentComm armory up north, then head east to the ERT shuttle and FTL jump to the station using the coordinates disk.[/color] [color=red][bold]Wait at least 5 minutes at CentComm for more ERT members to wake up before you leave. This is critical: departing early disobeys Central Command and will result in repercussions.[/bold][/color]

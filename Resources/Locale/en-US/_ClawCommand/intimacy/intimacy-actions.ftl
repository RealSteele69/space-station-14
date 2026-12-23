## Claw Command - intimacy panel: action lines.
## Keys: intimacy-act-<action>-<zone>-<firmness>-<n>, then -<action>-<zone>-<n>, -<action>-<firmness>-<n>, -<action>-<n>.
## The most specific key with any lines wins; one of its numbered variants is picked at random.
## Arguments: $user, $target, $part (zone name on the target), $through (" through her jumpsuit" or empty),
## $flourish (", grinning the whole time" or empty).

intimacy-act-fallback = {CAPITALIZE(THE($user))} touches {THE($target)}'s {$part}{$through}{$flourish}.

## Caress

intimacy-act-caress-gentle-1 = {CAPITALIZE(THE($user))} trails feather-light fingertips over {THE($target)}'s {$part}{$through}{$flourish}.
intimacy-act-caress-gentle-2 = {CAPITALIZE(THE($user))} lets {POSS-ADJ($user)} fingers drift softly across {THE($target)}'s {$part}{$through}{$flourish}.
intimacy-act-caress-firm-1 = {CAPITALIZE(THE($user))} runs a slow, sure palm over {THE($target)}'s {$part}{$through}{$flourish}.
intimacy-act-caress-firm-2 = {CAPITALIZE(THE($user))} smooths both hands over {THE($target)}'s {$part}{$through}, taking all the time in the world{$flourish}.
intimacy-act-caress-rough-1 = {CAPITALIZE(THE($user))} roams eager hands over {THE($target)}'s {$part}{$through}, unable to get enough{$flourish}.
intimacy-act-caress-rough-2 = {CAPITALIZE(THE($user))} drags {POSS-ADJ($user)} hands over {THE($target)}'s {$part}{$through} with open hunger{$flourish}.
intimacy-act-caress-face-gentle-1 = {CAPITALIZE(THE($user))} cups {THE($target)}'s cheek and brushes a thumb slowly along it{$flourish}.
intimacy-act-caress-face-firm-1 = {CAPITALIZE(THE($user))} tips {THE($target)}'s chin up with two fingers to look {OBJECT($target)} in the eyes{$flourish}.
intimacy-act-caress-groin-gentle-1 = {CAPITALIZE(THE($user))} lets {POSS-ADJ($user)} hand wander low over {THE($target)}'s hips{$through}, teasingly close{$flourish}.
intimacy-act-caress-groin-firm-1 = {CAPITALIZE(THE($user))} slides a slow, knowing hand between {THE($target)}'s thighs{$through}{$flourish}.
intimacy-act-caress-groin-rough-1 = {CAPITALIZE(THE($user))} palms {THE($target)} boldly{$through}, making {POSS-ADJ($user)} intentions very clear{$flourish}.

## Stroke

intimacy-act-stroke-gentle-1 = {CAPITALIZE(THE($user))} strokes {THE($target)}'s {$part}{$through} in long, soothing passes{$flourish}.
intimacy-act-stroke-gentle-2 = {CAPITALIZE(THE($user))} gently strokes {THE($target)}'s {$part}{$through}, slow and patient{$flourish}.
intimacy-act-stroke-firm-1 = {CAPITALIZE(THE($user))} strokes {THE($target)}'s {$part}{$through} with firm, unhurried sweeps{$flourish}.
intimacy-act-stroke-firm-2 = {CAPITALIZE(THE($user))} gives {THE($target)}'s {$part}{$through} one long, deliberate stroke after another{$flourish}.
intimacy-act-stroke-rough-1 = {CAPITALIZE(THE($user))} strokes {THE($target)}'s {$part}{$through} with eager, possessive pulls{$flourish}.
intimacy-act-stroke-rough-2 = {CAPITALIZE(THE($user))} runs a hungry hand along {THE($target)}'s {$part}{$through} again and again{$flourish}.
intimacy-act-stroke-hair-gentle-1 = {CAPITALIZE(THE($user))} runs {POSS-ADJ($user)} fingers slowly through {THE($target)}'s hair{$through}{$flourish}.
intimacy-act-stroke-hair-firm-1 = {CAPITALIZE(THE($user))} combs {POSS-ADJ($user)} fingers through {THE($target)}'s hair{$through}, nails grazing the scalp{$flourish}.
intimacy-act-stroke-tail-gentle-1 = {CAPITALIZE(THE($user))} strokes {THE($target)}'s tail from base to tip, smoothing it down{$flourish}.
intimacy-act-stroke-tail-rough-1 = {CAPITALIZE(THE($user))} runs {POSS-ADJ($user)} hand up {THE($target)}'s tail against the grain, slow and deliberate{$flourish}.

## Trace

intimacy-act-trace-gentle-1 = {CAPITALIZE(THE($user))} traces lazy circles over {THE($target)}'s {$part}{$through} with one fingertip{$flourish}.
intimacy-act-trace-gentle-2 = {CAPITALIZE(THE($user))} follows the line of {THE($target)}'s {$part}{$through} with a curious fingertip{$flourish}.
intimacy-act-trace-firm-1 = {CAPITALIZE(THE($user))} draws a slow, pressing line along {THE($target)}'s {$part}{$through}{$flourish}.
intimacy-act-trace-firm-2 = {CAPITALIZE(THE($user))} traces {THE($target)}'s {$part}{$through} with a thumb, pressing just enough to be felt{$flourish}.
intimacy-act-trace-rough-1 = {CAPITALIZE(THE($user))} drags a fingertip along {THE($target)}'s {$part}{$through}, leaving a trail of shivers{$flourish}.
intimacy-act-trace-rough-2 = {CAPITALIZE(THE($user))} traces {THE($target)}'s {$part}{$through} with blunt nails, slow and wicked{$flourish}.
intimacy-act-trace-lips-gentle-1 = {CAPITALIZE(THE($user))} runs a slow thumb along {THE($target)}'s bottom lip{$flourish}.
intimacy-act-trace-back-gentle-1 = {CAPITALIZE(THE($user))} runs a single fingertip down {THE($target)}'s spine{$through}{$flourish}.

## Grab

intimacy-act-squeeze-gentle-1 = {CAPITALIZE(THE($user))} gives {THE($target)}'s {$part}{$through} a soft, appreciative squeeze{$flourish}.
intimacy-act-squeeze-gentle-2 = {CAPITALIZE(THE($user))} cups and gently squeezes {THE($target)}'s {$part}{$through}{$flourish}.
intimacy-act-squeeze-firm-1 = {CAPITALIZE(THE($user))} takes a firm handful of {THE($target)}'s {$part}{$through}{$flourish}.
intimacy-act-squeeze-firm-2 = {CAPITALIZE(THE($user))} grips {THE($target)}'s {$part}{$through} and squeezes, slow and deliberate{$flourish}.
intimacy-act-squeeze-rough-1 = {CAPITALIZE(THE($user))} grabs {THE($target)}'s {$part}{$through} hard enough to make {POSS-ADJ($user)} intentions very clear{$flourish}.
intimacy-act-squeeze-rough-2 = {CAPITALIZE(THE($user))} seizes {THE($target)}'s {$part}{$through} with a greedy, possessive grip{$flourish}.

## Massage

intimacy-act-massage-gentle-1 = {CAPITALIZE(THE($user))} kneads {THE($target)}'s {$part}{$through} in slow, gentle circles{$flourish}.
intimacy-act-massage-gentle-2 = {CAPITALIZE(THE($user))} works the tension out of {THE($target)}'s {$part}{$through} with soft, patient thumbs{$flourish}.
intimacy-act-massage-firm-1 = {CAPITALIZE(THE($user))} massages {THE($target)}'s {$part}{$through} with deep, steady pressure{$flourish}.
intimacy-act-massage-firm-2 = {CAPITALIZE(THE($user))} digs {POSS-ADJ($user)} thumbs into {THE($target)}'s {$part}{$through}, chasing out every knot{$flourish}.
intimacy-act-massage-rough-1 = {CAPITALIZE(THE($user))} kneads {THE($target)}'s {$part}{$through} hard and thorough, until all the tension gives way{$flourish}.
intimacy-act-massage-rough-2 = {CAPITALIZE(THE($user))} works {THE($target)}'s {$part}{$through} over with strong, insistent hands{$flourish}.

## Tease

intimacy-act-tease-gentle-1 = {CAPITALIZE(THE($user))} teases {THE($target)}'s {$part}{$through} with barely-there touches{$flourish}.
intimacy-act-tease-gentle-2 = {CAPITALIZE(THE($user))} brushes {THE($target)}'s {$part}{$through} so lightly it's almost a promise{$flourish}.
intimacy-act-tease-firm-1 = {CAPITALIZE(THE($user))} teases {THE($target)}'s {$part}{$through} with slow, deliberate touches that stop just short{$flourish}.
intimacy-act-tease-firm-2 = {CAPITALIZE(THE($user))} circles {THE($target)}'s {$part}{$through} with maddening patience{$flourish}.
intimacy-act-tease-rough-1 = {CAPITALIZE(THE($user))} teases {THE($target)}'s {$part}{$through} mercilessly, pulling back the moment it starts to be too much{$flourish}.
intimacy-act-tease-rough-2 = {CAPITALIZE(THE($user))} torments {THE($target)}'s {$part}{$through} with wicked, unhurried touches{$flourish}.
intimacy-act-tease-groin-gentle-1 = {CAPITALIZE(THE($user))} lets {POSS-ADJ($user)} fingertips wander right to the edge of {THE($target)}'s most sensitive places{$through}, and no further{$flourish}.
intimacy-act-tease-groin-firm-1 = {CAPITALIZE(THE($user))} teases {THE($target)} right where it counts{$through}, slow and maddening{$flourish}.
intimacy-act-tease-groin-rough-1 = {CAPITALIZE(THE($user))} works {THE($target)} with a wicked, knowing hand{$through}, never quite giving enough{$flourish}.

## Cup

intimacy-act-cup-gentle-1 = {CAPITALIZE(THE($user))} cups {THE($target)}'s {$part}{$through} in a warm, careful palm{$flourish}.
intimacy-act-cup-gentle-2 = {CAPITALIZE(THE($user))} gently cradles {THE($target)}'s {$part}{$through} in one hand{$flourish}.
intimacy-act-cup-firm-1 = {CAPITALIZE(THE($user))} cups {THE($target)}'s {$part}{$through} and holds on, firm and sure{$flourish}.
intimacy-act-cup-firm-2 = {CAPITALIZE(THE($user))} fills {POSS-ADJ($user)} hands with {THE($target)}'s {$part}{$through}{$flourish}.
intimacy-act-cup-rough-1 = {CAPITALIZE(THE($user))} cups {THE($target)}'s {$part}{$through} with a greedy, claiming hand{$flourish}.
intimacy-act-cup-rough-2 = {CAPITALIZE(THE($user))} takes hold of {THE($target)}'s {$part}{$through} and doesn't let go{$flourish}.
intimacy-act-cup-face-gentle-1 = {CAPITALIZE(THE($user))} cups {THE($target)}'s face in both hands and just looks at {OBJECT($target)} for a long moment{$flourish}.
intimacy-act-cup-face-firm-1 = {CAPITALIZE(THE($user))} takes {THE($target)}'s face in both hands and draws {OBJECT($target)} close{$flourish}.
intimacy-act-cup-groin-gentle-1 = {CAPITALIZE(THE($user))} cups {THE($target)} between the legs{$through}, warm and slow{$flourish}.

## Pull close

intimacy-act-pullclose-gentle-1 = {CAPITALIZE(THE($user))} slips a hand to {THE($target)}'s {$part}{$through} and draws {OBJECT($target)} gently closer{$flourish}.
intimacy-act-pullclose-gentle-2 = {CAPITALIZE(THE($user))} coaxes {THE($target)} in by the {$part}{$through}{$flourish}.
intimacy-act-pullclose-firm-1 = {CAPITALIZE(THE($user))} pulls {THE($target)} flush against {OBJECT($user)} by the {$part}{$through}{$flourish}.
intimacy-act-pullclose-firm-2 = {CAPITALIZE(THE($user))} hooks a hand around {THE($target)}'s {$part}{$through} and reels {OBJECT($target)} in{$flourish}.
intimacy-act-pullclose-rough-1 = {CAPITALIZE(THE($user))} hauls {THE($target)} in by the {$part}{$through}, leaving no space at all between them{$flourish}.
intimacy-act-pullclose-rough-2 = {CAPITALIZE(THE($user))} yanks {THE($target)} close by the {$part}{$through}, impatient{$flourish}.

## Scritch

intimacy-act-scritch-gentle-1 = {CAPITALIZE(THE($user))} gives {THE($target)}'s {$part}{$through} soft, lazy scritches{$flourish}.
intimacy-act-scritch-gentle-2 = {CAPITALIZE(THE($user))} scratches gently at {THE($target)}'s {$part}{$through}, just the way that feels best{$flourish}.
intimacy-act-scritch-firm-1 = {CAPITALIZE(THE($user))} scritches {THE($target)}'s {$part}{$through} with firm, knowing fingers{$flourish}.
intimacy-act-scritch-firm-2 = {CAPITALIZE(THE($user))} finds the perfect spot on {THE($target)}'s {$part}{$through} and scratches right there{$flourish}.
intimacy-act-scritch-rough-1 = {CAPITALIZE(THE($user))} scritches {THE($target)}'s {$part}{$through} vigorously, merciless and affectionate{$flourish}.
intimacy-act-scritch-rough-2 = {CAPITALIZE(THE($user))} rakes blunt nails through {THE($target)}'s {$part}{$through}{$flourish}.
intimacy-act-scritch-ears-gentle-1 = {CAPITALIZE(THE($user))} scritches right behind {THE($target)}'s ears{$through}, the very best spot{$flourish}.
intimacy-act-scritch-ears-firm-1 = {CAPITALIZE(THE($user))} rubs {THE($target)}'s ears between finger and thumb, slow and thorough{$flourish}.

## Tickle

intimacy-act-tickle-gentle-1 = {CAPITALIZE(THE($user))} tickles {THE($target)}'s {$part}{$through} with wandering fingertips{$flourish}.
intimacy-act-tickle-gentle-2 = {CAPITALIZE(THE($user))} sneaks a light tickle over {THE($target)}'s {$part}{$through}{$flourish}.
intimacy-act-tickle-firm-1 = {CAPITALIZE(THE($user))} tickles {THE($target)}'s {$part}{$through} without any warning{$flourish}.
intimacy-act-tickle-firm-2 = {CAPITALIZE(THE($user))} goes for {THE($target)}'s {$part}{$through} with wriggling fingers{$flourish}.
intimacy-act-tickle-rough-1 = {CAPITALIZE(THE($user))} launches an all-out tickle attack on {THE($target)}'s {$part}{$through}{$flourish}.
intimacy-act-tickle-rough-2 = {CAPITALIZE(THE($user))} tickles {THE($target)}'s {$part}{$through} relentlessly, showing no mercy at all{$flourish}.

## Tug

intimacy-act-tug-gentle-1 = {CAPITALIZE(THE($user))} gives {THE($target)}'s {$part}{$through} a soft little tug{$flourish}.
intimacy-act-tug-gentle-2 = {CAPITALIZE(THE($user))} tugs lightly at {THE($target)}'s {$part}{$through}{$flourish}.
intimacy-act-tug-firm-1 = {CAPITALIZE(THE($user))} takes {THE($target)}'s {$part}{$through} in hand and tugs, firm and deliberate{$flourish}.
intimacy-act-tug-firm-2 = {CAPITALIZE(THE($user))} gives {THE($target)}'s {$part}{$through} a slow, insistent pull{$flourish}.
intimacy-act-tug-rough-1 = {CAPITALIZE(THE($user))} tugs {THE($target)}'s {$part}{$through} hard enough to steal a breath{$flourish}.
intimacy-act-tug-rough-2 = {CAPITALIZE(THE($user))} pulls at {THE($target)}'s {$part}{$through} with a firm, possessive grip{$flourish}.
intimacy-act-tug-hair-firm-1 = {CAPITALIZE(THE($user))} winds {THE($target)}'s hair around {POSS-ADJ($user)} fingers and tips {POSS-ADJ($target)} head back{$flourish}.
intimacy-act-tug-hair-rough-1 = {CAPITALIZE(THE($user))} takes a fistful of {THE($target)}'s hair{$through} and pulls, slow and commanding{$flourish}.
intimacy-act-tug-tail-firm-1 = {CAPITALIZE(THE($user))} wraps {THE($target)}'s tail around {POSS-ADJ($user)} hand and gives it a firm pull{$flourish}.
intimacy-act-tug-tail-rough-1 = {CAPITALIZE(THE($user))} pulls {THE($target)} back by the tail, firm and unmistakable{$flourish}.

## Swat

intimacy-act-swat-gentle-1 = {CAPITALIZE(THE($user))} gives {THE($target)}'s {$part}{$through} a playful little swat{$flourish}.
intimacy-act-swat-gentle-2 = {CAPITALIZE(THE($user))} pats {THE($target)}'s {$part}{$through} with a cheeky grin{$flourish}.
intimacy-act-swat-firm-1 = {CAPITALIZE(THE($user))} lands a smart swat on {THE($target)}'s {$part}{$through}{$flourish}.
intimacy-act-swat-firm-2 = {CAPITALIZE(THE($user))} gives {THE($target)}'s {$part}{$through} a firm, ringing swat{$flourish}.
intimacy-act-swat-rough-1 = {CAPITALIZE(THE($user))} delivers a sharp swat to {THE($target)}'s {$part}{$through} that makes {OBJECT($target)} jump{$flourish}.
intimacy-act-swat-rough-2 = {CAPITALIZE(THE($user))} swats {THE($target)}'s {$part}{$through} hard, then soothes the spot with a slow rub{$flourish}.

## Hold (hands)

intimacy-act-hold-gentle-1 = {CAPITALIZE(THE($user))} takes one of {THE($target)}'s hands{$through} and laces their fingers together{$flourish}.
intimacy-act-hold-gentle-2 = {CAPITALIZE(THE($user))} holds {THE($target)}'s hand{$through}, thumb tracing slow circles over the knuckles{$flourish}.
intimacy-act-hold-firm-1 = {CAPITALIZE(THE($user))} squeezes {THE($target)}'s hand{$through} tight and doesn't let go{$flourish}.
intimacy-act-hold-firm-2 = {CAPITALIZE(THE($user))} brings {THE($target)}'s hand{$through} up to rest over {POSS-ADJ($user)} heart{$flourish}.
intimacy-act-hold-rough-1 = {CAPITALIZE(THE($user))} pins {THE($target)}'s hands{$through} in {POSS-ADJ($user)} grip{$flourish}.
intimacy-act-hold-rough-2 = {CAPITALIZE(THE($user))} catches both of {THE($target)}'s wrists and holds them fast{$flourish}.

## Kiss

intimacy-act-kiss-gentle-1 = {CAPITALIZE(THE($user))} presses a soft kiss to {THE($target)}'s {$part}{$through}{$flourish}.
intimacy-act-kiss-gentle-2 = {CAPITALIZE(THE($user))} brushes {POSS-ADJ($user)} lips over {THE($target)}'s {$part}{$through}, barely there{$flourish}.
intimacy-act-kiss-firm-1 = {CAPITALIZE(THE($user))} kisses {THE($target)}'s {$part}{$through}, slow and lingering{$flourish}.
intimacy-act-kiss-firm-2 = {CAPITALIZE(THE($user))} plants a long, warm kiss on {THE($target)}'s {$part}{$through}{$flourish}.
intimacy-act-kiss-rough-1 = {CAPITALIZE(THE($user))} kisses {THE($target)}'s {$part}{$through} hungrily, again and again{$flourish}.
intimacy-act-kiss-rough-2 = {CAPITALIZE(THE($user))} covers {THE($target)}'s {$part}{$through} in deep, open-mouthed kisses{$flourish}.
intimacy-act-kiss-lips-gentle-1 = {CAPITALIZE(THE($user))} leans in and kisses {THE($target)} softly on the {$part}{$flourish}.
intimacy-act-kiss-lips-gentle-2 = {CAPITALIZE(THE($user))} presses {POSS-ADJ($user)} lips to {THE($target)}'s in a tender, unhurried kiss{$flourish}.
intimacy-act-kiss-lips-firm-1 = {CAPITALIZE(THE($user))} kisses {THE($target)} deeply, slow and sure{$flourish}.
intimacy-act-kiss-lips-firm-2 = {CAPITALIZE(THE($user))} draws {THE($target)} into a long, lingering kiss{$flourish}.
intimacy-act-kiss-lips-rough-1 = {CAPITALIZE(THE($user))} kisses {THE($target)} hard and hungry, leaving {OBJECT($target)} breathless{$flourish}.
intimacy-act-kiss-lips-rough-2 = {CAPITALIZE(THE($user))} claims {THE($target)}'s {$part} in a deep, desperate kiss{$flourish}.
intimacy-act-kiss-hands-gentle-1 = {CAPITALIZE(THE($user))} raises {THE($target)}'s hand and kisses the knuckles, one by one{$flourish}.
intimacy-act-kiss-neck-firm-1 = {CAPITALIZE(THE($user))} trails a line of slow kisses down the side of {THE($target)}'s neck{$through}{$flourish}.
intimacy-act-kiss-groin-gentle-1 = {CAPITALIZE(THE($user))} trails slow kisses down past {THE($target)}'s navel{$through}, unhurried{$flourish}.
intimacy-act-kiss-groin-firm-1 = {CAPITALIZE(THE($user))} presses lingering kisses low along {THE($target)}'s hips{$through}, closer and closer{$flourish}.
intimacy-act-kiss-groin-rough-1 = {CAPITALIZE(THE($user))} kisses a hungry path lower than {THE($target)} might have expected{$through}{$flourish}.

## Lick (bare skin only)

intimacy-act-lick-gentle-1 = {CAPITALIZE(THE($user))} runs the tip of {POSS-ADJ($user)} tongue slowly along {THE($target)}'s {$part}{$flourish}.
intimacy-act-lick-gentle-2 = {CAPITALIZE(THE($user))} gives {THE($target)}'s {$part} a slow, teasing lick{$flourish}.
intimacy-act-lick-firm-1 = {CAPITALIZE(THE($user))} licks a long, warm stripe across {THE($target)}'s {$part}{$flourish}.
intimacy-act-lick-firm-2 = {CAPITALIZE(THE($user))} drags {POSS-ADJ($user)} tongue over {THE($target)}'s {$part}, slow and deliberate{$flourish}.
intimacy-act-lick-rough-1 = {CAPITALIZE(THE($user))} licks {THE($target)}'s {$part} greedily{$flourish}.
intimacy-act-lick-rough-2 = {CAPITALIZE(THE($user))} laps hungrily at {THE($target)}'s {$part}, savouring every taste{$flourish}.
intimacy-act-lick-lips-gentle-1 = {CAPITALIZE(THE($user))} licks teasingly across {THE($target)}'s {$part} before kissing {OBJECT($target)}{$flourish}.
intimacy-act-lick-groin-gentle-1 = {CAPITALIZE(THE($user))} lets {POSS-ADJ($user)} tongue wander lower than polite company would allow{$flourish}.
intimacy-act-lick-groin-firm-1 = {CAPITALIZE(THE($user))} licks a slow, deliberate path low across {THE($target)}'s hips{$flourish}.
intimacy-act-lick-groin-rough-1 = {CAPITALIZE(THE($user))} dips low, tongue hungry and unhurried against {THE($target)}{$flourish}.

## Nibble

intimacy-act-nibble-gentle-1 = {CAPITALIZE(THE($user))} nibbles softly at {THE($target)}'s {$part}{$through}{$flourish}.
intimacy-act-nibble-gentle-2 = {CAPITALIZE(THE($user))} catches {THE($target)}'s {$part}{$through} between {POSS-ADJ($user)} teeth, feather-light{$flourish}.
intimacy-act-nibble-firm-1 = {CAPITALIZE(THE($user))} nips {THE($target)}'s {$part}{$through}, just enough to tingle{$flourish}.
intimacy-act-nibble-firm-2 = {CAPITALIZE(THE($user))} nibbles along {THE($target)}'s {$part}{$through} with slow, playful bites{$flourish}.
intimacy-act-nibble-rough-1 = {CAPITALIZE(THE($user))} nips hungrily at {THE($target)}'s {$part}{$through}{$flourish}.
intimacy-act-nibble-rough-2 = {CAPITALIZE(THE($user))} sinks {POSS-ADJ($user)} teeth into {THE($target)}'s {$part}{$through}, playful and possessive{$flourish}.
intimacy-act-nibble-lips-gentle-1 = {CAPITALIZE(THE($user))} catches {THE($target)}'s lower lip between {POSS-ADJ($user)} teeth and tugs softly{$flourish}.
intimacy-act-nibble-lips-firm-1 = {CAPITALIZE(THE($user))} nips {THE($target)}'s lip mid-kiss{$flourish}.
intimacy-act-nibble-ears-gentle-1 = {CAPITALIZE(THE($user))} nibbles at the edge of one of {THE($target)}'s ears{$through}{$flourish}.

## Nuzzle

intimacy-act-nuzzle-gentle-1 = {CAPITALIZE(THE($user))} nuzzles into {THE($target)}'s {$part}{$through} with a contented hum{$flourish}.
intimacy-act-nuzzle-gentle-2 = {CAPITALIZE(THE($user))} buries {POSS-ADJ($user)} face in {THE($target)}'s {$part}{$through}{$flourish}.
intimacy-act-nuzzle-firm-1 = {CAPITALIZE(THE($user))} nuzzles {THE($target)}'s {$part}{$through} insistently, breathing in {POSS-ADJ($target)} scent{$flourish}.
intimacy-act-nuzzle-firm-2 = {CAPITALIZE(THE($user))} rubs {POSS-ADJ($user)} cheek against {THE($target)}'s {$part}{$through} affectionately{$flourish}.
intimacy-act-nuzzle-rough-1 = {CAPITALIZE(THE($user))} nuzzles hungrily into {THE($target)}'s {$part}{$through}{$flourish}.
intimacy-act-nuzzle-rough-2 = {CAPITALIZE(THE($user))} presses {POSS-ADJ($user)} face into {THE($target)}'s {$part}{$through}, breathing {OBJECT($target)} in{$flourish}.

## Whisper (no firmness)

intimacy-act-whisper-1 = {CAPITALIZE(THE($user))} leans close and whispers something sweet against {THE($target)}'s {$part}{$flourish}.
intimacy-act-whisper-2 = {CAPITALIZE(THE($user))} breathes warm words against {THE($target)}'s {$part}, too low for anyone else to hear{$flourish}.
intimacy-act-whisper-3 = {CAPITALIZE(THE($user))} murmurs something wicked against {THE($target)}'s {$part}{$flourish}.
intimacy-act-whisper-4 = {CAPITALIZE(THE($user))} lets a slow, warm breath spill over {THE($target)}'s {$part}{$flourish}.
intimacy-act-whisper-5 = {CAPITALIZE(THE($user))} whispers exactly what {THE($target)} is in for, right against {POSS-ADJ($target)} {$part}{$flourish}.

## Love bite (bare skin only)

intimacy-act-lovebite-gentle-1 = {CAPITALIZE(THE($user))} leaves a soft, careful nip on {THE($target)}'s {$part}{$flourish}.
intimacy-act-lovebite-gentle-2 = {CAPITALIZE(THE($user))} presses {POSS-ADJ($user)} teeth lightly to {THE($target)}'s {$part} and soothes the spot with a kiss{$flourish}.
intimacy-act-lovebite-firm-1 = {CAPITALIZE(THE($user))} sucks a slow love bite into {THE($target)}'s {$part}{$flourish}.
intimacy-act-lovebite-firm-2 = {CAPITALIZE(THE($user))} marks {THE($target)}'s {$part} with a deliberate, lingering bite{$flourish}.
intimacy-act-lovebite-rough-1 = {CAPITALIZE(THE($user))} bites down on {THE($target)}'s {$part}, leaving a mark that will still be there tomorrow{$flourish}.
intimacy-act-lovebite-rough-2 = {CAPITALIZE(THE($user))} claims {THE($target)}'s {$part} with a hungry bite, then kisses the mark{$flourish}.

## Press against (body)

intimacy-act-pressclose-gentle-1 = {CAPITALIZE(THE($user))} presses gently against {THE($target)}'s {$part}{$through}{$flourish}.
intimacy-act-pressclose-gentle-2 = {CAPITALIZE(THE($user))} leans in, warm against {THE($target)}'s {$part}{$through}{$flourish}.
intimacy-act-pressclose-firm-1 = {CAPITALIZE(THE($user))} presses {POSS-ADJ($user)} body firmly against {THE($target)}'s {$part}{$through}{$flourish}.
intimacy-act-pressclose-firm-2 = {CAPITALIZE(THE($user))} closes the last of the space between them, flush against {THE($target)}'s {$part}{$through}{$flourish}.
intimacy-act-pressclose-rough-1 = {CAPITALIZE(THE($user))} crowds {THE($target)}, pressing hard against {POSS-ADJ($target)} {$part}{$through}{$flourish}.
intimacy-act-pressclose-rough-2 = {CAPITALIZE(THE($user))} presses against {THE($target)}'s {$part}{$through} with undisguised want{$flourish}.

## Grind against (body)

intimacy-act-grindagainst-gentle-1 = {CAPITALIZE(THE($user))} rocks slowly against {THE($target)}'s {$part}{$through}{$flourish}.
intimacy-act-grindagainst-gentle-2 = {CAPITALIZE(THE($user))} sways {POSS-ADJ($user)} hips against {THE($target)}'s {$part}{$through}, slow and teasing{$flourish}.
intimacy-act-grindagainst-firm-1 = {CAPITALIZE(THE($user))} grinds against {THE($target)}'s {$part}{$through} in a slow, firm roll{$flourish}.
intimacy-act-grindagainst-firm-2 = {CAPITALIZE(THE($user))} rolls {POSS-ADJ($user)} hips against {THE($target)}'s {$part}{$through}, unhurried and deliberate{$flourish}.
intimacy-act-grindagainst-rough-1 = {CAPITALIZE(THE($user))} grinds hard against {THE($target)}'s {$part}{$through}{$flourish}.
intimacy-act-grindagainst-rough-2 = {CAPITALIZE(THE($user))} grinds against {THE($target)}'s {$part}{$through} with greedy, rolling hips{$flourish}.

## Tail wrap

intimacy-act-tailwrap-gentle-1 = {CAPITALIZE(THE($user))} curls {POSS-ADJ($user)} tail around {THE($target)}'s {$part}{$through}{$flourish}.
intimacy-act-tailwrap-gentle-2 = {CAPITALIZE(THE($user))} loops {POSS-ADJ($user)} tail softly around {THE($target)}'s {$part}{$through}, like a hug{$flourish}.
intimacy-act-tailwrap-firm-1 = {CAPITALIZE(THE($user))} wraps {POSS-ADJ($user)} tail snugly around {THE($target)}'s {$part}{$through}{$flourish}.
intimacy-act-tailwrap-firm-2 = {CAPITALIZE(THE($user))} coils {POSS-ADJ($user)} tail around {THE($target)}'s {$part}{$through} and holds on{$flourish}.
intimacy-act-tailwrap-rough-1 = {CAPITALIZE(THE($user))} winds {POSS-ADJ($user)} tail tight around {THE($target)}'s {$part}{$through}, possessive{$flourish}.
intimacy-act-tailwrap-rough-2 = {CAPITALIZE(THE($user))} locks {POSS-ADJ($user)} tail around {THE($target)}'s {$part}{$through} and refuses to let go{$flourish}.

## Tail tease

intimacy-act-tailtease-gentle-1 = {CAPITALIZE(THE($user))} brushes the tip of {POSS-ADJ($user)} tail across {THE($target)}'s {$part}{$through}{$flourish}.
intimacy-act-tailtease-gentle-2 = {CAPITALIZE(THE($user))} flicks {POSS-ADJ($user)} tail lightly over {THE($target)}'s {$part}{$through}{$flourish}.
intimacy-act-tailtease-firm-1 = {CAPITALIZE(THE($user))} drags the tip of {POSS-ADJ($user)} tail slowly along {THE($target)}'s {$part}{$through}{$flourish}.
intimacy-act-tailtease-firm-2 = {CAPITALIZE(THE($user))} sweeps {POSS-ADJ($user)} tail over {THE($target)}'s {$part}{$through}, slow and deliberate{$flourish}.
intimacy-act-tailtease-rough-1 = {CAPITALIZE(THE($user))} teases {THE($target)}'s {$part}{$through} with quick, maddening flicks of {POSS-ADJ($user)} tail{$flourish}.
intimacy-act-tailtease-rough-2 = {CAPITALIZE(THE($user))} trails {POSS-ADJ($user)} tail over {THE($target)}'s {$part}{$through} again and again{$flourish}.

## Flourishes: closing clauses by intent, and by the actor's stance (dom / sub). Each starts with ", ".

intimacy-flourish-tender-1 = , savouring every second
intimacy-flourish-tender-2 = , slow and loving
intimacy-flourish-tender-3 = , eyes soft and warm
intimacy-flourish-tender-4 = , in no hurry at all
intimacy-flourish-tender-dom-1 = , gentle but entirely in charge
intimacy-flourish-tender-dom-2 = , unhurried and fully in control
intimacy-flourish-tender-sub-1 = , eager to please
intimacy-flourish-tender-sub-2 = , glancing up for approval

intimacy-flourish-teasing-1 = , stopping just short of more
intimacy-flourish-teasing-2 = , lingering just long enough to leave {OBJECT($target)} wanting
intimacy-flourish-teasing-3 = , then pulling away with a knowing smile
intimacy-flourish-teasing-4 = , every touch a slow promise
intimacy-flourish-teasing-dom-1 = , making {OBJECT($target)} wait for every inch
intimacy-flourish-teasing-dom-2 = , setting the pace and the terms
intimacy-flourish-teasing-sub-1 = , shy and daring at once
intimacy-flourish-teasing-sub-2 = , testing how much {SUBJECT($user)} can get away with

intimacy-flourish-playful-1 = , grinning the whole time
intimacy-flourish-playful-2 = , with a cheeky little smirk
intimacy-flourish-playful-3 = , clearly enjoying the reaction
intimacy-flourish-playful-4 = , stifling a giggle
intimacy-flourish-playful-dom-1 = , with the smug air of someone fully in control
intimacy-flourish-playful-dom-2 = , enjoying having {OBJECT($target)} at {POSS-ADJ($user)} mercy
intimacy-flourish-playful-sub-1 = , all bashful grins
intimacy-flourish-playful-sub-2 = , with a coy little smile

intimacy-flourish-hungry-1 = , wanting more and showing it
intimacy-flourish-hungry-2 = , breath coming quicker
intimacy-flourish-hungry-3 = , unable to keep {POSS-ADJ($user)} hands to {REFLEXIVE($user)}
intimacy-flourish-hungry-4 = , like {SUBJECT($user)} can't get enough
intimacy-flourish-hungry-dom-1 = , claiming every inch
intimacy-flourish-hungry-dom-2 = , firm and possessive
intimacy-flourish-hungry-sub-1 = , practically begging for more
intimacy-flourish-hungry-sub-2 = , desperate to please

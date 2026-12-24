## Claw Command - intimacy panel: size. How the two partners compare in height and weight, right now (growth and
## shrinking count), changes how things play out. Words, always from the side of whoever the line is about ($user,
## or side $a in positions):
##   overall size: bigger / much-bigger / huge, smaller / much-smaller / tiny
##   height (only while both stand): taller / much-taller / towering, shorter / much-shorter / dwarfed
##   weight: heavier / much-heavier / massive, lighter / much-lighter / featherweight
## A lookup falls back from the strongest word to the mildest, so "-bigger" lines also cover anyone much bigger.
## Keys:
##   intimacy-meet-<height word>                        sizing each other up as the moment starts
##   intimacy-act-<action>-<zone>-<word>, -<action>-<word>  whole action lines
##   intimacy-size-<means>-<zone>-<word>, -<means>-<level>-<word>, -<means>-<word>  closing clauses (", ...")
##   intimacy-pos-<position>-<word>                     side $a compared to side $b
##   intimacy-activity-<id>-<word>, -partner-<word>, -start-<word>
##   intimacy-react-size-<word>, intimacy-climax-<word>, intimacy-turn-<face|away>-<word>

## Sizing each other up, when the moment starts (both standing)

intimacy-meet-taller-1 = {CAPITALIZE(THE($user))} looks down at {THE($target)}, a fond little smile tugging at {POSS-ADJ($user)} lips.
intimacy-meet-taller-2 = {CAPITALIZE(THE($user))} tips {THE($target)}'s chin up with one finger, just to see {POSS-ADJ($target)} face properly.
intimacy-meet-much-taller-1 = {CAPITALIZE(THE($user))} has to look a long way down to meet {THE($target)}'s eyes, and very much likes the view.
intimacy-meet-much-taller-2 = {CAPITALIZE(THE($user))} leans down over {THE($target)}, casting a warm shadow over {OBJECT($target)}.
intimacy-meet-towering-1 = {CAPITALIZE(THE($user))} crouches low, and even then {THE($target)} has to look up to meet {POSS-ADJ($user)} eyes.
intimacy-meet-towering-2 = {CAPITALIZE(THE($user))} towers over {THE($target)}, then sinks down to bring {POSS-ADJ($user)} face anywhere near {POSS-ADJ($target)} own.
intimacy-meet-shorter-1 = {CAPITALIZE(THE($user))} tips {POSS-ADJ($user)} chin up to meet {THE($target)}'s gaze.
intimacy-meet-shorter-2 = {CAPITALIZE(THE($user))} rises onto {POSS-ADJ($user)} toes for a moment, just to get a little closer to {THE($target)}'s face.
intimacy-meet-much-shorter-1 = {CAPITALIZE(THE($user))} cranes {POSS-ADJ($user)} neck to meet {THE($target)}'s eyes, and doesn't mind one bit.
intimacy-meet-much-shorter-2 = {CAPITALIZE(THE($user))} looks a long way up at {THE($target)}, eyes bright.
intimacy-meet-dwarfed-1 = {CAPITALIZE(THE($user))} gazes a very long way up at {THE($target)}, entirely unbothered by the climb ahead.
intimacy-meet-dwarfed-2 = {CAPITALIZE(THE($user))} stands right at {THE($target)}'s feet and beams up at {OBJECT($target)}.

## Whole action lines

intimacy-act-kiss-lips-shorter-1 = {CAPITALIZE(THE($user))} rises up onto {POSS-ADJ($user)} toes to steal a kiss from {THE($target)}'s {$part}{$flourish}.
intimacy-act-kiss-lips-shorter-2 = {CAPITALIZE(THE($user))} catches {THE($target)} by the collar and tugs {OBJECT($target)} down into a kiss{$flourish}.
intimacy-act-kiss-lips-much-shorter-1 = {CAPITALIZE(THE($user))} stretches up as high as {SUBJECT($user)} can, and {THE($target)} bends down the rest of the way to meet the kiss{$flourish}.
intimacy-act-kiss-lips-much-shorter-2 = {CAPITALIZE(THE($user))} hooks both arms around {THE($target)}'s neck and hangs there, kissing {OBJECT($target)} on tiptoe{$flourish}.
intimacy-act-kiss-lips-dwarfed-1 = {CAPITALIZE(THE($user))} climbs halfway up {THE($target)} to plant a kiss on {POSS-ADJ($target)} {$part}{$flourish}.
intimacy-act-kiss-lips-taller-1 = {CAPITALIZE(THE($user))} tilts {THE($target)}'s chin up and bends down to kiss {OBJECT($target)}{$flourish}.
intimacy-act-kiss-lips-taller-2 = {CAPITALIZE(THE($user))} leans down and claims {THE($target)}'s {$part} in a slow kiss{$flourish}.
intimacy-act-kiss-lips-much-taller-1 = {CAPITALIZE(THE($user))} bends a long way down to kiss {THE($target)}, one hand cradling the back of {POSS-ADJ($target)} head{$flourish}.
intimacy-act-kiss-lips-much-taller-2 = {CAPITALIZE(THE($user))} stoops low and kisses {THE($target)}, who has to tip {POSS-ADJ($target)} head all the way back for it{$flourish}.
intimacy-act-kiss-lips-towering-1 = {CAPITALIZE(THE($user))} scoops {THE($target)} up to eye level and kisses {OBJECT($target)} right there in midair{$flourish}.
intimacy-act-kiss-lips-bigger-1 = {CAPITALIZE(THE($user))} kisses {THE($target)}, one big hand cradling {POSS-ADJ($target)} jaw{$flourish}.
intimacy-act-kiss-lips-smaller-1 = {CAPITALIZE(THE($user))} draws {THE($target)} close by the collar and kisses {OBJECT($target)}, small and fierce about it{$flourish}.
intimacy-act-kiss-hair-taller-1 = {CAPITALIZE(THE($user))} presses a kiss to the top of {THE($target)}'s head{$through}{$flourish}.
intimacy-act-kiss-hair-much-taller-1 = {CAPITALIZE(THE($user))} drops a kiss onto the top of {THE($target)}'s head{$through}, easy as anything{$flourish}.
intimacy-act-kiss-face-taller-1 = {CAPITALIZE(THE($user))} bends to press a kiss to {THE($target)}'s brow{$flourish}.
intimacy-act-kiss-face-shorter-1 = {CAPITALIZE(THE($user))} draws {THE($target)}'s face down between {POSS-ADJ($user)} hands and kisses {POSS-ADJ($target)} cheek{$flourish}.
intimacy-act-kiss-neck-taller-1 = {CAPITALIZE(THE($user))} bows {POSS-ADJ($user)} head to trail kisses along {THE($target)}'s neck{$through}{$flourish}.
intimacy-act-kiss-neck-much-shorter-1 = {CAPITALIZE(THE($user))} stretches up on tiptoe to kiss the hollow of {THE($target)}'s throat{$through}{$flourish}.
intimacy-act-kiss-chest-shorter-1 = {CAPITALIZE(THE($user))} presses a kiss right over {THE($target)}'s heart{$through}, exactly where {POSS-ADJ($user)} lips happen to reach{$flourish}.
intimacy-act-kiss-chest-much-shorter-1 = {CAPITALIZE(THE($user))} nuzzles in and kisses {THE($target)}'s {$part}{$through}, perfectly at {POSS-ADJ($user)} height{$flourish}.
intimacy-act-kiss-shoulders-much-shorter-1 = {CAPITALIZE(THE($user))} kisses {THE($target)}'s {$part}{$through}, the highest {SUBJECT($user)} can reach without help{$flourish}.

intimacy-act-nuzzle-chest-shorter-1 = {CAPITALIZE(THE($user))} nuzzles into {THE($target)}'s {$part}{$through}, a perfect fit{$flourish}.
intimacy-act-nuzzle-chest-much-shorter-1 = {CAPITALIZE(THE($user))} buries {POSS-ADJ($user)} face in {THE($target)}'s {$part}{$through}, right where it fits best{$flourish}.
intimacy-act-nuzzle-hair-taller-1 = {CAPITALIZE(THE($user))} buries {POSS-ADJ($user)} nose in {THE($target)}'s hair{$through} and breathes {OBJECT($target)} in{$flourish}.
intimacy-act-nuzzle-neck-taller-1 = {CAPITALIZE(THE($user))} stoops to nuzzle into the curve of {THE($target)}'s neck{$through}{$flourish}.
intimacy-act-nuzzle-neck-shorter-1 = {CAPITALIZE(THE($user))} tugs {THE($target)} down just enough to nuzzle into {POSS-ADJ($target)} neck{$through}{$flourish}.
intimacy-act-nuzzle-much-smaller-1 = {CAPITALIZE(THE($user))} nuzzles into {THE($target)}'s {$part}{$through}, small enough to tuck right in{$flourish}.

intimacy-act-whisper-taller-1 = {CAPITALIZE(THE($user))} bends down to breathe something sweet against {THE($target)}'s {$part}{$flourish}.
intimacy-act-whisper-much-taller-1 = {CAPITALIZE(THE($user))} stoops all the way down to murmur against {THE($target)}'s {$part}, voice a low, warm rumble{$flourish}.
intimacy-act-whisper-shorter-1 = {CAPITALIZE(THE($user))} tugs {THE($target)} down by the collar to whisper something wicked against {POSS-ADJ($target)} {$part}{$flourish}.
intimacy-act-whisper-much-shorter-1 = {CAPITALIZE(THE($user))} beckons {THE($target)} all the way down, then whispers against {POSS-ADJ($target)} {$part} with a grin{$flourish}.
intimacy-act-whisper-bigger-1 = {CAPITALIZE(THE($user))} murmurs against {THE($target)}'s {$part}, a low rumble {THE($target)} can feel more than hear{$flourish}.
intimacy-act-whisper-smaller-1 = {CAPITALIZE(THE($user))} whispers against {THE($target)}'s {$part} in a soft little voice that makes {POSS-ADJ($target)} knees go weak{$flourish}.

intimacy-act-nibble-ears-taller-1 = {CAPITALIZE(THE($user))} leans down to nibble at the edge of {THE($target)}'s ear{$through}{$flourish}.
intimacy-act-lovebite-neck-taller-1 = {CAPITALIZE(THE($user))} bends to {THE($target)}'s {$part} and leaves a slow, lingering mark{$flourish}.
intimacy-act-lovebite-neck-shorter-1 = {CAPITALIZE(THE($user))} pulls {THE($target)} down to {POSS-ADJ($user)} level and marks {POSS-ADJ($target)} {$part} with a slow bite{$flourish}.

intimacy-act-hold-hands-bigger-1 = {CAPITALIZE(THE($user))} takes {THE($target)}'s hand{$through}, {POSS-ADJ($target)} fingers all but swallowed up in {POSS-ADJ($user)} grip{$flourish}.
intimacy-act-hold-hands-bigger-2 = {CAPITALIZE(THE($user))} wraps {POSS-ADJ($user)} big hand around {THE($target)}'s smaller one{$through} and holds it close{$flourish}.
intimacy-act-hold-hands-much-bigger-1 = {CAPITALIZE(THE($user))} folds {THE($target)}'s small hand{$through} away entirely inside {POSS-ADJ($user)} own{$flourish}.
intimacy-act-hold-hands-huge-1 = {CAPITALIZE(THE($user))} offers a single fingertip, and {THE($target)} wraps both hands around it{$flourish}.
intimacy-act-hold-hands-smaller-1 = {CAPITALIZE(THE($user))} slips {POSS-ADJ($user)} small hand into {THE($target)}'s bigger one{$through} and squeezes{$flourish}.
intimacy-act-hold-hands-much-smaller-1 = {CAPITALIZE(THE($user))} holds on to {THE($target)}'s hand{$through} with both of {POSS-ADJ($user)} own, since one isn't nearly enough{$flourish}.
intimacy-act-hold-hands-tiny-1 = {CAPITALIZE(THE($user))} hugs one of {THE($target)}'s fingers{$through} with both arms{$flourish}.

intimacy-act-pullclose-bigger-1 = {CAPITALIZE(THE($user))} hooks an arm around {THE($target)}'s {$part}{$through} and draws {OBJECT($target)} in without the slightest effort{$flourish}.
intimacy-act-pullclose-much-bigger-1 = {CAPITALIZE(THE($user))} gathers {THE($target)} in by the {$part}{$through}, moving {OBJECT($target)} as easily as a pillow{$flourish}.
intimacy-act-pullclose-huge-1 = {CAPITALIZE(THE($user))} scoops {THE($target)} in with one hand at {POSS-ADJ($target)} {$part}{$through}, all of {OBJECT($target)} at once{$flourish}.
intimacy-act-pullclose-smaller-1 = {CAPITALIZE(THE($user))} tugs at {THE($target)}'s {$part}{$through}, and {THE($target)} lets {REFLEXIVE($target)} be reeled in{$flourish}.
intimacy-act-pullclose-much-smaller-1 = {CAPITALIZE(THE($user))} hauls on {THE($target)}'s {$part}{$through} with all {POSS-ADJ($user)} might, and {THE($target)} indulgently lets {REFLEXIVE($target)} be pulled in{$flourish}.
intimacy-act-pullclose-taller-1 = {CAPITALIZE(THE($user))} draws {THE($target)} in by the {$part}{$through} until {POSS-ADJ($target)} head is tucked under {POSS-ADJ($user)} chin{$flourish}.
intimacy-act-pullclose-shorter-1 = {CAPITALIZE(THE($user))} pulls {THE($target)} close by the {$part}{$through}, cheek coming to rest against {POSS-ADJ($target)} chest{$flourish}.

intimacy-act-squeeze-bigger-1 = {CAPITALIZE(THE($user))} takes a big, easy handful of {THE($target)}'s {$part}{$through}{$flourish}.
intimacy-act-squeeze-much-bigger-1 = {CAPITALIZE(THE($user))} closes one broad hand around {THE($target)}'s {$part}{$through}, covering far more than a smaller hand could{$flourish}.
intimacy-act-squeeze-smaller-1 = {CAPITALIZE(THE($user))} grabs at {THE($target)}'s {$part}{$through} with both hands, since there's so much more of {OBJECT($target)} to hold{$flourish}.
intimacy-act-squeeze-much-smaller-1 = {CAPITALIZE(THE($user))} squeezes {THE($target)}'s {$part}{$through} with both small hands, delighted by the sheer size of {OBJECT($target)}{$flourish}.

intimacy-act-caress-much-bigger-1 = {CAPITALIZE(THE($user))} runs one big hand over {THE($target)}'s {$part}{$through}, covering everything in a single slow pass{$flourish}.
intimacy-act-caress-huge-1 = {CAPITALIZE(THE($user))} strokes {THE($target)}'s {$part}{$through} with a single careful fingertip, the only part of {POSS-ADJ($user)} hand small enough{$flourish}.
intimacy-act-caress-much-smaller-1 = {CAPITALIZE(THE($user))} smooths both small hands over {THE($target)}'s {$part}{$through}, exploring every inch{$flourish}.
intimacy-act-caress-tiny-1 = {CAPITALIZE(THE($user))} lays {POSS-ADJ($user)} whole self against {THE($target)}'s {$part}{$through} in a full-body caress{$flourish}.

intimacy-act-stroke-hair-taller-1 = {CAPITALIZE(THE($user))} strokes {THE($target)}'s hair{$through} from above, slow and fond{$flourish}.
intimacy-act-stroke-hair-much-bigger-1 = {CAPITALIZE(THE($user))} smooths one big palm over {THE($target)}'s whole head{$through}{$flourish}.
intimacy-act-stroke-tail-much-bigger-1 = {CAPITALIZE(THE($user))} runs {THE($target)}'s whole tail through one big hand, base to tip{$flourish}.
intimacy-act-stroke-tail-much-smaller-1 = {CAPITALIZE(THE($user))} hugs {THE($target)}'s big tail to {POSS-ADJ($user)} chest and strokes it with both hands{$flourish}.

intimacy-act-massage-bigger-1 = {CAPITALIZE(THE($user))} works over {THE($target)}'s {$part}{$through} with big, strong thumbs, finding every knot with ease{$flourish}.
intimacy-act-massage-much-bigger-1 = {CAPITALIZE(THE($user))} kneads {THE($target)}'s {$part}{$through} with one broad hand, careful not to squash {OBJECT($target)}{$flourish}.
intimacy-act-massage-smaller-1 = {CAPITALIZE(THE($user))} kneads {THE($target)}'s {$part}{$through}, putting {POSS-ADJ($user)} whole weight into it{$flourish}.
intimacy-act-massage-much-smaller-1 = {CAPITALIZE(THE($user))} leans {POSS-ADJ($user)} whole body into massaging {THE($target)}'s {$part}{$through}, determined to get every knot{$flourish}.
intimacy-act-massage-back-much-smaller-1 = {CAPITALIZE(THE($user))} climbs onto {THE($target)}'s back{$through} to knead it properly, knees and all{$flourish}.
intimacy-act-massage-back-tiny-1 = {CAPITALIZE(THE($user))} walks slowly up and down {THE($target)}'s back{$through}, kneading with {POSS-ADJ($user)} little {$ufeet}{$flourish}.

intimacy-act-scritch-much-bigger-1 = {CAPITALIZE(THE($user))} scritches {THE($target)}'s {$part}{$through} with one big, careful fingertip{$flourish}.
intimacy-act-scritch-much-smaller-1 = {CAPITALIZE(THE($user))} scritches {THE($target)}'s {$part}{$through} with both hands at once, thorough as can be{$flourish}.
intimacy-act-scritch-hair-taller-1 = {CAPITALIZE(THE($user))} scritches the top of {THE($target)}'s head{$through}, right where {POSS-ADJ($user)} hand naturally rests{$flourish}.

intimacy-act-tickle-much-bigger-1 = {CAPITALIZE(THE($user))} tickles {THE($target)}'s {$part}{$through}, and there's no wriggling free from someone that much bigger{$flourish}.
intimacy-act-tickle-much-smaller-1 = {CAPITALIZE(THE($user))} launches a tiny but relentless tickle offensive on {THE($target)}'s {$part}{$through}{$flourish}.

intimacy-act-swat-bigger-1 = {CAPITALIZE(THE($user))} lands a swat on {THE($target)}'s {$part}{$through} with one broad palm{$flourish}.
intimacy-act-swat-much-bigger-1 = {CAPITALIZE(THE($user))} gives {THE($target)}'s {$part}{$through} a swat with a hand big enough to cover the lot{$flourish}.
intimacy-act-swat-smaller-1 = {CAPITALIZE(THE($user))} gives {THE($target)}'s {$part}{$through} a cheeky swat, small but mighty{$flourish}.
intimacy-act-swat-dwarfed-1 = {CAPITALIZE(THE($user))} swats {THE($target)}'s {$part}{$through}, conveniently right at {POSS-ADJ($user)} eye level{$flourish}.

intimacy-act-cup-face-bigger-1 = {CAPITALIZE(THE($user))} cups {THE($target)}'s face in one big palm, thumb stroking {POSS-ADJ($target)} cheek{$flourish}.
intimacy-act-cup-face-huge-1 = {CAPITALIZE(THE($user))} cups {THE($target)}'s whole head in one palm, as gently as {SUBJECT($user)} would hold a bird{$flourish}.
intimacy-act-cup-face-smaller-1 = {CAPITALIZE(THE($user))} takes {THE($target)}'s face in both small hands, palms warm against {POSS-ADJ($target)} cheeks{$flourish}.
intimacy-act-cup-face-shorter-1 = {CAPITALIZE(THE($user))} takes {THE($target)}'s face in both hands and draws {OBJECT($target)} down to {POSS-ADJ($user)} level{$flourish}.
intimacy-act-cup-chest-bigger-1 = {CAPITALIZE(THE($user))} cups {THE($target)}'s {$part}{$through} in one big, warm hand{$flourish}.
intimacy-act-cup-rear-bigger-1 = {CAPITALIZE(THE($user))} cups {THE($target)}'s {$part}{$through} in one broad palm, all of it at once{$flourish}.
intimacy-act-cup-rear-smaller-1 = {CAPITALIZE(THE($user))} grabs two generous handfuls of {THE($target)}'s {$part}{$through} and squeezes, delighted{$flourish}.

intimacy-act-tease-much-bigger-1 = {CAPITALIZE(THE($user))} teases {THE($target)}'s {$part}{$through} with just the tip of one big finger, maddeningly careful{$flourish}.
intimacy-act-tease-much-smaller-1 = {CAPITALIZE(THE($user))} teases {THE($target)}'s {$part}{$through} with quick little fingers, darting in and out of reach{$flourish}.

intimacy-act-tug-hair-taller-1 = {CAPITALIZE(THE($user))} tips {THE($target)}'s head back by the hair to look down into {POSS-ADJ($target)} eyes{$flourish}.
intimacy-act-tug-tail-much-bigger-1 = {CAPITALIZE(THE($user))} reels {THE($target)} in by the tail, hand over hand, with no effort at all{$flourish}.
intimacy-act-tug-tail-much-smaller-1 = {CAPITALIZE(THE($user))} hangs off {THE($target)}'s tail with {POSS-ADJ($user)} whole weight until {THE($target)} gives in and comes closer{$flourish}.

intimacy-act-pressclose-bigger-1 = {CAPITALIZE(THE($user))} presses against {THE($target)}'s {$part}{$through}, {POSS-ADJ($user)} bigger body wrapping warm around {OBJECT($target)}{$flourish}.
intimacy-act-pressclose-much-bigger-1 = {CAPITALIZE(THE($user))} leans {POSS-ADJ($user)} whole warm weight against {THE($target)}'s {$part}{$through}, all but swallowing {OBJECT($target)} up{$flourish}.
intimacy-act-pressclose-smaller-1 = {CAPITALIZE(THE($user))} snuggles in against {THE($target)}'s {$part}{$through}, tucked into all that warmth{$flourish}.
intimacy-act-pressclose-much-smaller-1 = {CAPITALIZE(THE($user))} presses {POSS-ADJ($user)} whole self against {THE($target)}'s {$part}{$through}, small and snug{$flourish}.
intimacy-act-pressclose-chest-shorter-1 = {CAPITALIZE(THE($user))} presses close, {POSS-ADJ($user)} face tucked against {THE($target)}'s {$part}{$through}{$flourish}.
intimacy-act-pressclose-chest-taller-1 = {CAPITALIZE(THE($user))} pulls {THE($target)} flush against {POSS-ADJ($user)} chest, {POSS-ADJ($target)} head tucked under {POSS-ADJ($user)} chin{$flourish}.

intimacy-act-grindagainst-bigger-1 = {CAPITALIZE(THE($user))} rolls {POSS-ADJ($user)} hips against {THE($target)}'s {$part}{$through}, moving {OBJECT($target)} with every slow push{$flourish}.
intimacy-act-grindagainst-much-bigger-1 = {CAPITALIZE(THE($user))} grinds against {THE($target)}'s {$part}{$through}, a slow, heavy roll that rocks all of {OBJECT($target)}{$flourish}.
intimacy-act-grindagainst-smaller-1 = {CAPITALIZE(THE($user))} rocks against {THE($target)}'s {$part}{$through}, putting {POSS-ADJ($user)} whole body into every roll{$flourish}.
intimacy-act-grindagainst-much-smaller-1 = {CAPITALIZE(THE($user))} wriggles against {THE($target)}'s {$part}{$through} with eager, determined rolls{$flourish}.
intimacy-act-grindagainst-thighs-shorter-1 = {CAPITALIZE(THE($user))} grinds against {THE($target)}'s {$part}{$through}, the perfect height for it{$flourish}.

intimacy-act-tailwrap-bigger-1 = {CAPITALIZE(THE($user))} wraps {POSS-ADJ($user)} long tail around {THE($target)}'s {$part}{$through}, with plenty to spare{$flourish}.
intimacy-act-tailwrap-much-bigger-1 = {CAPITALIZE(THE($user))} coils {POSS-ADJ($user)} tail twice around {THE($target)}'s {$part}{$through} and still has tail left over{$flourish}.
intimacy-act-tailwrap-huge-1 = {CAPITALIZE(THE($user))} wraps {POSS-ADJ($user)} tail around all of {THE($target)}, a warm, living blanket{$flourish}.
intimacy-act-tailwrap-smaller-1 = {CAPITALIZE(THE($user))} curls {POSS-ADJ($user)} tail as far around {THE($target)}'s {$part}{$through} as it will go{$flourish}.
intimacy-act-tailtease-much-bigger-1 = {CAPITALIZE(THE($user))} sweeps the tip of {POSS-ADJ($user)} tail across {THE($target)}'s {$part}{$through}, the tip alone bigger than {POSS-ADJ($target)} hand{$flourish}.

intimacy-act-lick-huge-1 = {CAPITALIZE(THE($user))} licks a long, warm stripe across {THE($target)}'s {$part} with a tongue bigger than {POSS-ADJ($target)} hand{$flourish}.

intimacy-act-footsie-much-bigger-1 = {CAPITALIZE(THE($user))} runs the sole of one big foot along {THE($target)}'s {$part}{$through}, covering a lot of {OBJECT($target)} in one pass{$flourish}.
intimacy-act-footsie-much-smaller-1 = {CAPITALIZE(THE($user))} pokes {THE($target)}'s {$part}{$through} with little toes, giggling{$flourish}.
intimacy-act-footpress-much-smaller-1 = {CAPITALIZE(THE($user))} plants one small foot on {THE($target)}'s {$part}{$through}, which barely covers any of {OBJECT($target)} at all{$flourish}.
intimacy-act-footpress-much-bigger-1 = {CAPITALIZE(THE($user))} rests one of {POSS-ADJ($user)} big {$ufeet} on {THE($target)}'s {$part}{$through}, gently, all of {POSS-ADJ($target)} attention suddenly on it{$flourish}.

## Closing clauses (", ...") while both stand: reaching up, bending down

intimacy-size-hands-high-shorter-1 = , reaching up to do it
intimacy-size-hands-high-shorter-2 = , up on {POSS-ADJ($user)} toes
intimacy-size-hands-high-much-shorter-1 = , stretching up as high as {SUBJECT($user)} can
intimacy-size-hands-high-much-shorter-2 = , once {THE($target)} kindly bends down a little
intimacy-size-hands-high-dwarfed-1 = , clambering halfway up {OBJECT($target)} to get there
intimacy-size-hands-high-taller-1 = , looking down at {OBJECT($target)} fondly
intimacy-size-hands-high-much-taller-1 = , reaching easily down from far above
intimacy-size-hands-upper-much-shorter-1 = , reaching up to do it
intimacy-size-hands-low-taller-1 = , bending down a little
intimacy-size-hands-low-much-taller-1 = , stooping low to reach
intimacy-size-hands-hair-taller-1 = , looking down at the top of {POSS-ADJ($target)} head fondly

intimacy-size-mouth-high-shorter-1 = , rising up on {POSS-ADJ($user)} toes to reach
intimacy-size-mouth-high-shorter-2 = , tugging {OBJECT($target)} down a little first
intimacy-size-mouth-high-much-shorter-1 = , up on tiptoe with {THE($target)} bending down to meet {OBJECT($user)}
intimacy-size-mouth-high-much-shorter-2 = , pulling {OBJECT($target)} down by the collar to reach
intimacy-size-mouth-high-dwarfed-1 = , having climbed up {OBJECT($target)} to get there
intimacy-size-mouth-high-taller-1 = , bending down to {OBJECT($target)}
intimacy-size-mouth-high-taller-2 = , stooping to reach
intimacy-size-mouth-high-much-taller-1 = , bending a long way down to reach
intimacy-size-mouth-high-towering-1 = , lifting {OBJECT($target)} up to meet {OBJECT($user)} halfway
intimacy-size-mouth-upper-shorter-1 = , right at the perfect height for it
intimacy-size-mouth-upper-much-shorter-1 = , {POSS-ADJ($user)} face already right where it needs to be
intimacy-size-mouth-upper-taller-1 = , bending down to get there
intimacy-size-mouth-upper-much-taller-1 = , stooping low

intimacy-size-body-shorter-1 = , {POSS-ADJ($user)} head tucked under {THE($target)}'s chin
intimacy-size-body-much-shorter-1 = , cheek pressed to {THE($target)}'s chest
intimacy-size-body-taller-1 = , {POSS-ADJ($user)} chin resting on top of {THE($target)}'s head
intimacy-size-body-much-taller-1 = , {THE($target)} tucked right under {POSS-ADJ($user)} chin

## Closing clauses in any position: big hands, small hands

intimacy-size-hands-bigger-1 = , {POSS-ADJ($user)} big hands making {OBJECT($target)} feel wonderfully small
intimacy-size-hands-bigger-2 = , {POSS-ADJ($user)} hands dwarfing {THE($target)}'s own
intimacy-size-hands-bigger-3 = , with the easy care of someone much bigger
intimacy-size-hands-much-bigger-1 = , {POSS-ADJ($user)} big hands all but swallowing {OBJECT($target)} up
intimacy-size-hands-much-bigger-2 = , one broad palm covering more of {OBJECT($target)} than two small hands could
intimacy-size-hands-huge-1 = , with one enormous fingertip, as gently as {SUBJECT($user)} can
intimacy-size-hands-huge-2 = , careful as can be with someone so small
intimacy-size-hands-smaller-1 = , small hands eager and busy
intimacy-size-hands-smaller-2 = , making up for small hands with sheer enthusiasm
intimacy-size-hands-much-smaller-1 = , both small hands needed for what {THE($target)} could do with one
intimacy-size-hands-much-smaller-2 = , small hands roaming over so very much of {OBJECT($target)}
intimacy-size-hands-tiny-1 = , {POSS-ADJ($user)} whole body leaning into it
intimacy-size-hands-waist-bigger-1 = , {POSS-ADJ($user)} hands fitting {POSS-ADJ($target)} waist perfectly
intimacy-size-hands-waist-much-bigger-1 = , {POSS-ADJ($user)} hands nearly spanning {POSS-ADJ($target)} whole waist
intimacy-size-hands-hips-bigger-1 = , broad hands fitting {POSS-ADJ($target)} hips just right
intimacy-size-hands-face-bigger-1 = , {POSS-ADJ($user)} palm cradling nearly all of {POSS-ADJ($target)} face
intimacy-size-hands-rear-bigger-1 = , with a big, appreciative handful
intimacy-size-hands-feet-bigger-1 = , {POSS-ADJ($target)} {$part} small in {POSS-ADJ($user)} big hands
intimacy-size-hands-feet-smaller-1 = , needing both hands for each of {POSS-ADJ($target)} big {$part}

intimacy-size-mouth-bigger-1 = , warm breath washing over {OBJECT($target)}
intimacy-size-mouth-much-bigger-1 = , {POSS-ADJ($user)} big frame curled down over {OBJECT($target)}
intimacy-size-mouth-smaller-1 = , small and eager
intimacy-size-mouth-much-smaller-1 = , dwarfed by {OBJECT($target)} and loving every inch

intimacy-size-body-bigger-1 = , {POSS-ADJ($user)} bigger body all but engulfing {OBJECT($target)}
intimacy-size-body-bigger-2 = , a warm wall of {OBJECT($user)} for {THE($target)} to melt into
intimacy-size-body-much-bigger-1 = , {THE($target)} almost lost against all of {OBJECT($user)}
intimacy-size-body-smaller-1 = , fitting against {OBJECT($target)} just so
intimacy-size-body-smaller-2 = , tucked in snug against {POSS-ADJ($target)} bigger frame
intimacy-size-body-much-smaller-1 = , {POSS-ADJ($user)} whole body fitting against {OBJECT($target)} like it was made to

intimacy-size-tail-bigger-1 = , with tail to spare
intimacy-size-tail-smaller-1 = , {POSS-ADJ($user)} tail only just long enough

intimacy-size-feet-bigger-1 = , one big foot covering a lot of {OBJECT($target)}
intimacy-size-feet-smaller-1 = , small toes curling eagerly
intimacy-size-feet-much-smaller-1 = , {POSS-ADJ($user)} little {$ufeet} busy and nimble

## Positions: side $a compared to side $b

intimacy-pos-close-taller-1 = {CAPITALIZE(THE($a))} and {THE($b)} ease apart a little, {THE($a)} still looking down at {THE($b)} fondly.
intimacy-pos-close-shorter-1 = {CAPITALIZE(THE($a))} and {THE($b)} ease apart a little, {THE($a)} still gazing up at {THE($b)}.

intimacy-pos-embrace-bigger-1 = {CAPITALIZE(THE($a))} gathers {THE($b)} into a warm embrace, {POSS-ADJ($b)} head tucked snugly under {POSS-ADJ($a)} chin.
intimacy-pos-embrace-bigger-2 = {CAPITALIZE(THE($a))} wraps {THE($b)} up completely, arms all the way around {OBJECT($b)}.
intimacy-pos-embrace-much-bigger-1 = {CAPITALIZE(THE($a))} sweeps {THE($b)} into a hug so big and warm that {POSS-ADJ($b)} feet nearly leave the floor.
intimacy-pos-embrace-huge-1 = {CAPITALIZE(THE($a))} folds {THE($b)} into {POSS-ADJ($a)} arms, and {THE($b)} all but disappears in there.
intimacy-pos-embrace-smaller-1 = {CAPITALIZE(THE($a))} throws {POSS-ADJ($a)} arms around {THE($b)} and holds on tight, cheek pressed to {POSS-ADJ($b)} chest.
intimacy-pos-embrace-much-smaller-1 = {CAPITALIZE(THE($a))} hugs {THE($b)} around the middle, face buried in {POSS-ADJ($b)} chest, and {THE($b)} wraps around {OBJECT($a)} in return.
intimacy-pos-embrace-tiny-1 = {CAPITALIZE(THE($a))} hugs {THE($b)}'s leg with all {POSS-ADJ($a)} might, until {THE($b)} laughs and scoops {OBJECT($a)} up into a proper embrace.

intimacy-pos-slowdance-taller-1 = {CAPITALIZE(THE($a))} draws {THE($b)} into a slow dance, {POSS-ADJ($b)} head resting under {POSS-ADJ($a)} chin.
intimacy-pos-slowdance-much-taller-1 = {CAPITALIZE(THE($a))} bends to take {THE($b)}'s hand and leads {OBJECT($b)} into a slow dance, {POSS-ADJ($b)} cheek against {POSS-ADJ($a)} chest.
intimacy-pos-slowdance-shorter-1 = {CAPITALIZE(THE($a))} takes {THE($b)}'s hand and draws {OBJECT($b)} into a slow dance, cheek resting against {POSS-ADJ($b)} chest.
intimacy-pos-slowdance-much-shorter-1 = {CAPITALIZE(THE($a))} pulls {THE($b)} into a slow dance, arms around {POSS-ADJ($b)} waist since that's as high as they reach.

intimacy-pos-holdfrombehind-bigger-1 = {CAPITALIZE(THE($a))} wraps {THE($b)} up from behind, arms enveloping {OBJECT($b)} entirely.
intimacy-pos-holdfrombehind-bigger-2 = {CAPITALIZE(THE($a))} pulls {THE($b)} back against {POSS-ADJ($a)} chest and rests {POSS-ADJ($a)} chin on top of {POSS-ADJ($b)} head.
intimacy-pos-holdfrombehind-much-bigger-1 = {CAPITALIZE(THE($a))} folds {THE($b)} into {POSS-ADJ($a)} arms from behind, {THE($b)} small and snug against {POSS-ADJ($a)} chest.
intimacy-pos-holdfrombehind-smaller-1 = {CAPITALIZE(THE($a))} slips {POSS-ADJ($a)} arms around {THE($b)} from behind and presses {POSS-ADJ($a)} cheek to {POSS-ADJ($b)} back.
intimacy-pos-holdfrombehind-much-smaller-1 = {CAPITALIZE(THE($a))} hugs {THE($b)} from behind, arms around {POSS-ADJ($b)} waist and face pressed between {POSS-ADJ($b)} shoulder blades.

intimacy-pos-againstwall-bigger-1 = {CAPITALIZE(THE($a))} backs {THE($b)} against the wall and looms over {OBJECT($b)}, one forearm braced above {POSS-ADJ($b)} head.
intimacy-pos-againstwall-much-bigger-1 = {CAPITALIZE(THE($a))} pins {THE($b)} to the wall with {POSS-ADJ($a)} whole body, and there's nowhere {THE($b)} would rather be.
intimacy-pos-againstwall-smaller-1 = {CAPITALIZE(THE($a))} backs {THE($b)} up against the wall, then grabs {POSS-ADJ($b)} collar and pulls {OBJECT($b)} down to {POSS-ADJ($a)} level.
intimacy-pos-againstwall-much-smaller-1 = {CAPITALIZE(THE($a))} herds {THE($b)} up against the wall, and {THE($b)}, far bigger, lets {REFLEXIVE($b)} be pinned anyway.

intimacy-pos-kneelingbefore-much-bigger-1 = {CAPITALIZE(THE($a))} kneels before {THE($b)}, and even on {POSS-ADJ($a)} knees {POSS-ADJ($a)} eyes are nearly level with {POSS-ADJ($b)} own.
intimacy-pos-kneelingbefore-smaller-1 = {CAPITALIZE(THE($a))} sinks to {POSS-ADJ($a)} knees before {THE($b)} and gazes a long way up.
intimacy-pos-kneelingbefore-much-smaller-1 = {CAPITALIZE(THE($a))} kneels at {THE($b)}'s feet, {THE($b)} towering high above {OBJECT($a)}.

intimacy-pos-allfours-bigger-1 = {CAPITALIZE(THE($a))} guides {THE($b)} down onto all fours and settles in behind {OBJECT($b)}, broad hands spanning {POSS-ADJ($b)} hips.
intimacy-pos-allfours-much-bigger-1 = {CAPITALIZE(THE($b))} sinks onto hands and knees, and {THE($a)} kneels over {OBJECT($b)} from behind, covering {OBJECT($b)} completely.
intimacy-pos-allfours-smaller-1 = {CAPITALIZE(THE($b))} sinks onto hands and knees, and {THE($a)} kneels close behind, both hands on {POSS-ADJ($b)} hips.
intimacy-pos-allfours-much-smaller-1 = {CAPITALIZE(THE($b))} gets down onto all fours, and {THE($a)} kneels up tall behind {OBJECT($b)} to make up the difference.

intimacy-pos-lapfacing-bigger-1 = {CAPITALIZE(THE($a))} pulls {THE($b)} down into {POSS-ADJ($a)} lap, face to face, a perfect fit.
intimacy-pos-lapfacing-much-bigger-1 = {CAPITALIZE(THE($a))} lifts {THE($b)} into {POSS-ADJ($a)} lap with no effort at all and settles {OBJECT($b)} face to face.
intimacy-pos-lapfacing-smaller-1 = {CAPITALIZE(THE($b))} settles into {THE($a)}'s lap, face to face, and {THE($a)} has to tip {POSS-ADJ($a)} head back to look up at {OBJECT($b)}.
intimacy-pos-lapfacing-much-smaller-1 = {CAPITALIZE(THE($b))} lowers {REFLEXIVE($b)} carefully into {THE($a)}'s lap, far too big for it, and neither of them minds one bit.

intimacy-pos-lapfacingaway-bigger-1 = {CAPITALIZE(THE($a))} draws {THE($b)} back into {POSS-ADJ($a)} lap, {THE($b)} tucked snugly against {POSS-ADJ($a)} chest.
intimacy-pos-lapfacingaway-much-bigger-1 = {CAPITALIZE(THE($a))} settles {THE($b)} in {POSS-ADJ($a)} lap and rests {POSS-ADJ($a)} chin on top of {POSS-ADJ($b)} head.
intimacy-pos-lapfacingaway-smaller-1 = {CAPITALIZE(THE($b))} settles back into {THE($a)}'s lap, and {THE($a)} has to peek around {OBJECT($b)} to see anything at all.
intimacy-pos-lapfacingaway-much-smaller-1 = {CAPITALIZE(THE($b))} settles back into {THE($a)}'s lap and all but hides {OBJECT($a)} from view.

intimacy-pos-lappillow-bigger-1 = {CAPITALIZE(THE($b))} lies down with {POSS-ADJ($b)} head in {THE($a)}'s lap, and {THE($a)} rests one big hand on {POSS-ADJ($b)} hair.
intimacy-pos-lappillow-smaller-1 = {CAPITALIZE(THE($b))} rests {POSS-ADJ($b)} head in {THE($a)}'s lap, which it fills completely.

intimacy-pos-cuddle-bigger-1 = {CAPITALIZE(THE($a))} and {THE($b)} lie down together, {THE($a)} curled all the way around {THE($b)}.
intimacy-pos-cuddle-much-bigger-1 = {CAPITALIZE(THE($a))} lies down and gathers {THE($b)} in, wrapping around {OBJECT($b)} like a warm, living blanket.
intimacy-pos-cuddle-smaller-1 = {CAPITALIZE(THE($a))} and {THE($b)} lie down together, {THE($a)} tucked in snug against {THE($b)}'s chest.
intimacy-pos-cuddle-much-smaller-1 = {CAPITALIZE(THE($a))} curls up against {THE($b)}, small enough to fit entirely in {POSS-ADJ($b)} arms.

intimacy-pos-spooning-bigger-1 = {CAPITALIZE(THE($a))} curls up behind {THE($b)}, {THE($b)} fitting perfectly into the curve of {POSS-ADJ($a)} body.
intimacy-pos-spooning-much-bigger-1 = {CAPITALIZE(THE($a))} wraps all the way around {THE($b)} from behind, the biggest of big spoons.
intimacy-pos-spooning-smaller-1 = {CAPITALIZE(THE($a))} curls up behind {THE($b)}, the smaller big spoon, arms only just reaching around.
intimacy-pos-spooning-much-smaller-1 = {CAPITALIZE(THE($a))} insists on being the big spoon anyway, clinging happily to {THE($b)}'s back.

intimacy-pos-ontop-heavier-1 = {CAPITALIZE(THE($b))} lies back, and {THE($a)} settles over {OBJECT($b)}, a warm, solid weight pressing {OBJECT($b)} down.
intimacy-pos-ontop-much-heavier-1 = {CAPITALIZE(THE($a))} eases {THE($b)} down onto {POSS-ADJ($b)} back and covers {OBJECT($b)} completely, careful with all that weight.
intimacy-pos-ontop-lighter-1 = {CAPITALIZE(THE($b))} lies back, and {THE($a)} settles on top, light and easy.
intimacy-pos-ontop-much-lighter-1 = {CAPITALIZE(THE($a))} climbs on top of {THE($b)} and stretches out on {POSS-ADJ($b)} chest, small enough to fit there entirely.
intimacy-pos-ontop-bigger-1 = {CAPITALIZE(THE($a))} moves over {THE($b)}, broad shoulders blotting out everything else.
intimacy-pos-ontop-smaller-1 = {CAPITALIZE(THE($a))} clambers up on top of {THE($b)}, who makes for a very comfortable bed.

intimacy-pos-astride-heavier-1 = {CAPITALIZE(THE($a))} straddles {THE($b)}'s hips and settles {POSS-ADJ($a)} full weight down on {OBJECT($b)}.
intimacy-pos-astride-much-heavier-1 = {CAPITALIZE(THE($a))} lowers {REFLEXIVE($a)} carefully astride {THE($b)}, and {THE($b)} sinks a little under all that lovely weight.
intimacy-pos-astride-lighter-1 = {CAPITALIZE(THE($a))} swings a leg over {THE($b)} and perches astride {POSS-ADJ($b)} hips, hardly any weight at all.
intimacy-pos-astride-much-lighter-1 = {CAPITALIZE(THE($a))} climbs up onto {THE($b)} and sits astride {OBJECT($b)}, knees barely spanning {POSS-ADJ($b)} hips.

intimacy-pos-betweenthighs-bigger-1 = {CAPITALIZE(THE($b))} lies back, and {THE($a)} settles between {POSS-ADJ($b)} thighs, broad shoulders easing them wide.
intimacy-pos-betweenthighs-smaller-1 = {CAPITALIZE(THE($a))} nestles between {THE($b)}'s thighs, small enough to fit there with room to spare.

intimacy-pos-toptotail-bigger-1 = {CAPITALIZE(THE($a))} and {THE($b)} settle head to toe, {THE($a)}'s long frame curled around to make it work.
intimacy-pos-toptotail-smaller-1 = {CAPITALIZE(THE($a))} and {THE($b)} settle head to toe, {THE($a)} snuggled up small against all of {THE($b)}.

## Lifted and carried (the one lifting is side $a)

intimacy-pos-carried-1 = {CAPITALIZE(THE($a))} lifts {THE($b)} up, and {THE($b)} wraps {POSS-ADJ($b)} legs around {POSS-ADJ($a)} waist.
intimacy-pos-carried-2 = {CAPITALIZE(THE($a))} hoists {THE($b)} off {POSS-ADJ($b)} feet, and {THE($b)} locks {POSS-ADJ($b)} arms around {POSS-ADJ($a)} neck.
intimacy-pos-carried-heavier-1 = {CAPITALIZE(THE($a))} lifts {THE($b)} easily and holds {OBJECT($b)} there, {POSS-ADJ($b)} legs wrapped snug around {POSS-ADJ($a)} waist.
intimacy-pos-carried-much-heavier-1 = {CAPITALIZE(THE($a))} scoops {THE($b)} up as if {SUBJECT($b)} weighed nothing at all, and {THE($b)} wraps {POSS-ADJ($b)} legs around {OBJECT($a)}.
intimacy-pos-carried-much-heavier-2 = {CAPITALIZE(THE($a))} swings {THE($b)} up onto {POSS-ADJ($a)} hips with one arm, effortless.
intimacy-pos-carried-massive-1 = {CAPITALIZE(THE($a))} plucks {THE($b)} off the floor one-handed and settles {OBJECT($b)} against {POSS-ADJ($a)} chest.

intimacy-pos-liftedagainstwall-1 = {CAPITALIZE(THE($a))} lifts {THE($b)} against the wall, and {THE($b)} wraps {POSS-ADJ($b)} legs tight around {OBJECT($a)}.
intimacy-pos-liftedagainstwall-2 = {CAPITALIZE(THE($a))} pins {THE($b)} up against the wall, holding {OBJECT($b)} there with {POSS-ADJ($a)} hips and hands.
intimacy-pos-liftedagainstwall-heavier-1 = {CAPITALIZE(THE($a))} hitches {THE($b)} up the wall with ease, and {THE($b)} hooks {POSS-ADJ($b)} ankles behind {POSS-ADJ($a)} back.
intimacy-pos-liftedagainstwall-much-heavier-1 = {CAPITALIZE(THE($a))} lifts {THE($b)} clean off the floor and pins {OBJECT($b)} high against the wall, {POSS-ADJ($b)} feet dangling far from the ground.

intimacy-pos-cradled-1 = {CAPITALIZE(THE($a))} sweeps {THE($b)} off {POSS-ADJ($b)} feet and into {POSS-ADJ($a)} arms.
intimacy-pos-cradled-2 = {CAPITALIZE(THE($a))} scoops {THE($b)} up, one arm under {POSS-ADJ($b)} back and one under {POSS-ADJ($b)} knees.
intimacy-pos-cradled-heavier-1 = {CAPITALIZE(THE($a))} carries {THE($b)} easily, and {THE($b)} loops {POSS-ADJ($b)} arms around {POSS-ADJ($a)} neck.
intimacy-pos-cradled-much-heavier-1 = {CAPITALIZE(THE($a))} lifts {THE($b)} as if {SUBJECT($b)} weighed nothing, cradling {OBJECT($b)} close to {POSS-ADJ($a)} chest.
intimacy-pos-cradled-massive-1 = {CAPITALIZE(THE($a))} gathers {THE($b)} up in the crook of one arm, the way someone might carry a sleepy cat.

intimacy-pos-overtheshoulder-1 = {CAPITALIZE(THE($a))} hoists {THE($b)} over {POSS-ADJ($a)} shoulder, rear in the air, ignoring every playful protest.
intimacy-pos-overtheshoulder-2 = {CAPITALIZE(THE($a))} throws {THE($b)} over one shoulder like a prize and carries {OBJECT($b)} off.
intimacy-pos-overtheshoulder-much-heavier-1 = {CAPITALIZE(THE($a))} slings {THE($b)} over one shoulder without breaking stride, one hand resting very deliberately on {POSS-ADJ($b)} rear.

intimacy-pos-ontheshoulders-1 = {CAPITALIZE(THE($a))} lifts {THE($b)} up onto {POSS-ADJ($a)} shoulders, {POSS-ADJ($b)} thighs coming to rest on either side of {POSS-ADJ($a)} head.
intimacy-pos-ontheshoulders-2 = {CAPITALIZE(THE($a))} hoists {THE($b)} up high, and {THE($b)} holds on to {POSS-ADJ($a)} head to steady {REFLEXIVE($b)}.
intimacy-pos-ontheshoulders-massive-1 = {CAPITALIZE(THE($a))} sets {THE($b)} up on {POSS-ADJ($a)} shoulders as easily as setting down a cup.

intimacy-pos-upsidedownlift-1 = {CAPITALIZE(THE($a))} lifts {THE($b)} clean off the floor and turns {OBJECT($b)} upside down against {POSS-ADJ($a)} body, {POSS-ADJ($b)} legs over {POSS-ADJ($a)} shoulders.
intimacy-pos-upsidedownlift-2 = {CAPITALIZE(THE($a))} flips {THE($b)} upside down with a grin and holds {OBJECT($b)} close by the hips, each of them face to face with the other's hips.
intimacy-pos-upsidedownlift-massive-1 = {CAPITALIZE(THE($a))} hangs {THE($b)} upside down against {POSS-ADJ($a)} chest with one arm, steady as a rock.

## Size play

intimacy-pos-kneelingeyetoeye-1 = {CAPITALIZE(THE($a))} sinks to {POSS-ADJ($a)} knees in front of {THE($b)}, and at last they're eye to eye.
intimacy-pos-kneelingeyetoeye-2 = {CAPITALIZE(THE($a))} kneels down to {THE($b)}'s level, and {THE($b)} steps right up close.
intimacy-pos-kneelingeyetoeye-huge-1 = {CAPITALIZE(THE($a))} kneels, then sits back on {POSS-ADJ($a)} heels, and even then {THE($b)} has to stretch up to meet {OBJECT($a)}.

intimacy-pos-dancingonfeet-1 = {CAPITALIZE(THE($a))} lifts {THE($b)} up to stand on {POSS-ADJ($a)} {$afeet}, and they start to sway together.
intimacy-pos-dancingonfeet-2 = {CAPITALIZE(THE($b))} steps up onto {THE($a)}'s {$afeet}, and {THE($a)} wraps {OBJECT($b)} up and begins to dance.

intimacy-pos-perchedonknee-1 = {CAPITALIZE(THE($a))} pats {POSS-ADJ($a)} knee, and {THE($b)} hops up to perch on it.
intimacy-pos-perchedonknee-2 = {CAPITALIZE(THE($a))} lifts {THE($b)} onto one knee, where {SUBJECT($b)} {CONJUGATE-BASIC($b, "fit", "fits")} with room to spare.
intimacy-pos-perchedonknee-huge-1 = {CAPITALIZE(THE($a))} sets {THE($b)} on {POSS-ADJ($a)} knee, which for {THE($b)} is more like a comfortable bench.

intimacy-pos-thighride-1 = {CAPITALIZE(THE($a))} lies back, and {THE($b)} swings a leg over one of {POSS-ADJ($a)} thighs and settles astride it.
intimacy-pos-thighride-2 = {CAPITALIZE(THE($b))} straddles {THE($a)}'s thigh with a wicked little smile, and {THE($a)} flexes it just to tease.
intimacy-pos-thighride-much-heavier-1 = {CAPITALIZE(THE($a))} lies back and lifts {THE($b)} onto one broad thigh as if {SUBJECT($b)} weighed nothing.

intimacy-pos-ontheirchest-1 = {CAPITALIZE(THE($a))} lies back, and {THE($b)} climbs up to stretch out on {POSS-ADJ($a)} chest.
intimacy-pos-ontheirchest-2 = {CAPITALIZE(THE($a))} pulls {THE($b)} down onto {POSS-ADJ($a)} chest, where {SUBJECT($b)} {CONJUGATE-BASIC($b, "fit", "fits")} completely.
intimacy-pos-ontheirchest-huge-1 = {CAPITALIZE(THE($b))} curls up in the middle of {THE($a)}'s chest, rising and falling with every slow breath.

intimacy-pos-caged-1 = {CAPITALIZE(THE($a))} braces over {THE($b)} on {POSS-ADJ($a)} forearms, covering {OBJECT($b)} completely.
intimacy-pos-caged-2 = {CAPITALIZE(THE($b))} lies back, and {THE($a)} settles over {OBJECT($b)} like a warm, solid roof, careful of {POSS-ADJ($a)} weight.
intimacy-pos-caged-huge-1 = {CAPITALIZE(THE($a))} curls over {THE($b)} entirely, a warm little cave with {THE($b)} safe inside.

intimacy-pos-cuppedinhands-1 = {CAPITALIZE(THE($a))} scoops {THE($b)} up in both cupped {$ahands} and lifts {OBJECT($b)} up to {POSS-ADJ($a)} face.
intimacy-pos-cuppedinhands-2 = {CAPITALIZE(THE($a))} holds out {POSS-ADJ($a)} {$ahands}, and {THE($b)} climbs in and curls up in {POSS-ADJ($a)} palms.

## Activities: $user (the line is about them) compared to $target

intimacy-activity-makeout-start-taller-1 = {CAPITALIZE(THE($user))} bends down and pulls {THE($target)} into a kiss that doesn't stop.
intimacy-activity-makeout-start-shorter-1 = {CAPITALIZE(THE($user))} pulls {THE($target)} down by the collar into a kiss that doesn't stop.
intimacy-activity-makeout-taller-1 = {CAPITALIZE(THE($user))} kisses {THE($target)} deeply, bending down to meet {OBJECT($target)} each time.
intimacy-activity-makeout-taller-2 = {CAPITALIZE(THE($user))} cradles the back of {THE($target)}'s head, tilting {OBJECT($target)} up for another kiss.
intimacy-activity-makeout-much-taller-1 = {CAPITALIZE(THE($user))} lifts {THE($target)}'s chin and stoops for kiss after kiss.
intimacy-activity-makeout-towering-1 = {CAPITALIZE(THE($user))} simply picks {THE($target)} up to kiss {OBJECT($target)} properly, {POSS-ADJ($target)} feet dangling.
intimacy-activity-makeout-shorter-1 = {CAPITALIZE(THE($user))} kisses {THE($target)} on tiptoe, fingers curled in {POSS-ADJ($target)} collar.
intimacy-activity-makeout-shorter-2 = {CAPITALIZE(THE($user))} tugs {THE($target)} down into another kiss.
intimacy-activity-makeout-much-shorter-1 = {CAPITALIZE(THE($user))} hangs off {THE($target)}'s neck, kissing {OBJECT($target)} breathless.
intimacy-activity-makeout-bigger-1 = {CAPITALIZE(THE($user))} kisses {THE($target)} slow and deep, one big hand cradling {POSS-ADJ($target)} jaw.
intimacy-activity-makeout-smaller-1 = {CAPITALIZE(THE($user))} cups {THE($target)}'s face in both hands and kisses {OBJECT($target)} hungrily.
intimacy-activity-makeout-partner-taller-1 = {CAPITALIZE(THE($user))} leans down to kiss {THE($target)} back.
intimacy-activity-makeout-partner-shorter-1 = {CAPITALIZE(THE($user))} rises up on tiptoe to kiss {THE($target)} back.
intimacy-activity-makeout-partner-bigger-1 = {CAPITALIZE(THE($user))} kisses {THE($target)} back, holding {OBJECT($target)} close against {POSS-ADJ($user)} bigger frame.
intimacy-activity-makeout-partner-smaller-1 = {CAPITALIZE(THE($user))} clings to {THE($target)}, kissing back eagerly.

intimacy-activity-sway-start-much-taller-1 = {CAPITALIZE(THE($user))} invites {THE($target)} to stand on {POSS-ADJ($user)} {$ufeet} and starts to sway.
intimacy-activity-sway-taller-1 = {CAPITALIZE(THE($user))} sways with {THE($target)}, chin resting on top of {POSS-ADJ($target)} head.
intimacy-activity-sway-much-taller-1 = {CAPITALIZE(THE($user))} lets {THE($target)} stand on {POSS-ADJ($user)} {$ufeet} and sways them both slowly around.
intimacy-activity-sway-shorter-1 = {CAPITALIZE(THE($user))} sways with {POSS-ADJ($user)} cheek pressed to {THE($target)}'s chest, listening to {POSS-ADJ($target)} heartbeat.
intimacy-activity-sway-partner-taller-1 = {CAPITALIZE(THE($user))} hums softly into {THE($target)}'s hair as they dance.
intimacy-activity-sway-partner-shorter-1 = {CAPITALIZE(THE($user))} rests {POSS-ADJ($user)} head against {THE($target)}'s chest as they sway.

intimacy-activity-snuggle-bigger-1 = {CAPITALIZE(THE($user))} wraps {THE($target)} up completely, a warm, protective cocoon.
intimacy-activity-snuggle-bigger-2 = {CAPITALIZE(THE($user))} tucks {THE($target)} in close under {POSS-ADJ($user)} chin.
intimacy-activity-snuggle-much-bigger-1 = {CAPITALIZE(THE($user))} curls around {THE($target)} like a dragon around {POSS-ADJ($user)} favourite treasure.
intimacy-activity-snuggle-smaller-1 = {CAPITALIZE(THE($user))} burrows into {THE($target)}'s warmth, perfectly sheltered.
intimacy-activity-snuggle-much-smaller-1 = {CAPITALIZE(THE($user))} curls up small against {THE($target)}, utterly enveloped.
intimacy-activity-snuggle-partner-bigger-1 = {CAPITALIZE(THE($user))} curls around {THE($target)} protectively.
intimacy-activity-snuggle-partner-smaller-1 = {CAPITALIZE(THE($user))} nestles deeper into {THE($target)}'s arms, small and safe.

intimacy-activity-pamper-bigger-1 = {CAPITALIZE(THE($user))} strokes {THE($target)}'s hair with one big, gentle hand.
intimacy-activity-pamper-much-bigger-1 = {CAPITALIZE(THE($user))} cradles {THE($target)}'s head in one palm and strokes {POSS-ADJ($target)} hair with the other.
intimacy-activity-pamper-huge-1 = {CAPITALIZE(THE($user))} strokes {THE($target)} from head to toe with a single, careful fingertip.
intimacy-activity-pamper-smaller-1 = {CAPITALIZE(THE($user))} combs both small hands through {THE($target)}'s hair, very thorough.
intimacy-activity-pamper-partner-smaller-1 = {CAPITALIZE(THE($user))} melts into {THE($target)}'s big hands with a blissful sigh.

intimacy-activity-grind-bigger-1 = {CAPITALIZE(THE($user))} rolls against {THE($target)}, moving {OBJECT($target)} with every slow push of {POSS-ADJ($user)} hips.
intimacy-activity-grind-much-bigger-1 = {CAPITALIZE(THE($user))} holds {THE($target)} close and grinds against {OBJECT($target)}, all that size moving with slow, easy power.
intimacy-activity-grind-smaller-1 = {CAPITALIZE(THE($user))} rocks against {THE($target)}, putting {POSS-ADJ($user)} whole body into it.
intimacy-activity-grind-much-smaller-1 = {CAPITALIZE(THE($user))} wriggles against {THE($target)} with eager, determined rolls.
intimacy-activity-grind-partner-bigger-1 = {CAPITALIZE(THE($user))} pulls {THE($target)} in tighter, effortlessly.
intimacy-activity-grind-partner-smaller-1 = {CAPITALIZE(THE($user))} pushes back against {THE($target)}, hands braced on {POSS-ADJ($target)} broad shoulders.

intimacy-activity-makelove-start-bigger-1 = {CAPITALIZE(THE($user))} gathers {THE($target)} close, and there's nothing between them anymore but warmth.
intimacy-activity-makelove-start-smaller-1 = {CAPITALIZE(THE($user))} pulls {THE($target)} down to {OBJECT($user)}, and there's nothing between them anymore.
intimacy-activity-makelove-bigger-1 = {CAPITALIZE(THE($user))} holds {THE($target)} securely in place, every movement slow and powerful.
intimacy-activity-makelove-bigger-2 = {CAPITALIZE(THE($user))} moves with {THE($target)} in long, deep strokes, covering {OBJECT($target)} completely.
intimacy-activity-makelove-much-bigger-1 = {CAPITALIZE(THE($user))} cradles {THE($target)} in {POSS-ADJ($user)} arms, moving with careful, rolling power.
intimacy-activity-makelove-smaller-1 = {CAPITALIZE(THE($user))} moves with {THE($target)} eagerly, clinging to {POSS-ADJ($target)} bigger frame.
intimacy-activity-makelove-much-smaller-1 = {CAPITALIZE(THE($user))} rocks into {THE($target)} with eager, tireless energy, small but very determined.
intimacy-activity-makelove-partner-bigger-1 = {CAPITALIZE(THE($user))} wraps {THE($target)} up in {POSS-ADJ($user)} arms and pulls {OBJECT($target)} closer still.
intimacy-activity-makelove-partner-smaller-1 = {CAPITALIZE(THE($user))} clings to {THE($target)}'s broad back, gasping.
intimacy-activity-makelove-partner-much-smaller-1 = {CAPITALIZE(THE($user))} clings to {THE($target)}'s shoulders, utterly overwhelmed in the best way.

intimacy-activity-ride-start-lighter-1 = {CAPITALIZE(THE($user))} climbs onto {THE($target)}, light as a feather, and starts to move.
intimacy-activity-ride-start-heavier-1 = {CAPITALIZE(THE($user))} lowers {REFLEXIVE($user)} onto {THE($target)} with slow, heavy intent.
intimacy-activity-ride-lighter-1 = {CAPITALIZE(THE($user))} rides {THE($target)}, light enough that {THE($target)} lifts {OBJECT($user)} right along with every move.
intimacy-activity-ride-much-lighter-1 = {CAPITALIZE(THE($user))} rides {THE($target)} while {POSS-ADJ($target)} hands on {POSS-ADJ($user)} hips do half the work, lifting {OBJECT($user)} with ease.
intimacy-activity-ride-heavier-1 = {CAPITALIZE(THE($user))} rides {THE($target)} slow and heavy, rolling {POSS-ADJ($user)} hips with all of {POSS-ADJ($user)} weight.
intimacy-activity-ride-much-heavier-1 = {CAPITALIZE(THE($user))} sinks down on {THE($target)} with all of {POSS-ADJ($user)} glorious weight, slow and deep.
intimacy-activity-ride-partner-heavier-1 = {CAPITALIZE(THE($user))} grips {THE($target)}'s hips and lifts {OBJECT($target)} effortlessly, guiding every move.
intimacy-activity-ride-partner-lighter-1 = {CAPITALIZE(THE($user))} gasps under {THE($target)}'s weight, holding on to {POSS-ADJ($target)} thighs.

intimacy-activity-worship-bigger-1 = {CAPITALIZE(THE($user))} holds {THE($target)}'s hips in place with big, steady hands, utterly devoted.
intimacy-activity-worship-smaller-1 = {CAPITALIZE(THE($user))} devotes {REFLEXIVE($user)} to {THE($target)}, small hands gripping {POSS-ADJ($target)} thighs.
intimacy-activity-worship-partner-bigger-1 = {CAPITALIZE(THE($user))} rests one big hand on {THE($target)}'s head, guiding gently.
intimacy-activity-worship-partner-smaller-1 = {CAPITALIZE(THE($user))} trembles under {THE($target)}'s attention, small and overwhelmed.

intimacy-activity-footrub-bigger-1 = {CAPITALIZE(THE($user))} rubs {THE($target)}'s {$tfeet} with big, warm hands that cover each sole entirely.
intimacy-activity-footrub-much-bigger-1 = {CAPITALIZE(THE($user))} cradles both of {THE($target)}'s {$tfeet} in one big hand and rubs them with the other.
intimacy-activity-footrub-smaller-1 = {CAPITALIZE(THE($user))} works on {THE($target)}'s big {$tfeet} with both hands and all {POSS-ADJ($user)} strength.
intimacy-activity-footrub-much-smaller-1 = {CAPITALIZE(THE($user))} hugs one of {THE($target)}'s {$tfeet} to {POSS-ADJ($user)} chest and kneads it with both arms.

intimacy-activity-adorefeet-much-bigger-1 = {CAPITALIZE(THE($user))} lifts {THE($target)}'s little {$tfeet} to {POSS-ADJ($user)} lips, one at a time.
intimacy-activity-adorefeet-much-smaller-1 = {CAPITALIZE(THE($user))} kisses {POSS-ADJ($user)} way across {THE($target)}'s big {$tfeet}, a long and very happy journey.

intimacy-activity-footplay-much-bigger-1 = {CAPITALIZE(THE($user))} presses one big foot down on {THE($target)}, covering a great deal of {OBJECT($target)} at once.
intimacy-activity-footplay-much-smaller-1 = {CAPITALIZE(THE($user))} teases {THE($target)} with {POSS-ADJ($user)} small {$ufeet}, quick and nimble.

## Reactions: the one reacting ($user) compared to the partner

intimacy-react-size-smaller-1 = {CAPITALIZE(THE($user))} melts against {THE($target)}, feeling small and utterly safe.
intimacy-react-size-smaller-2 = {CAPITALIZE(THE($user))} looks up at {THE($target)} with shining eyes.
intimacy-react-size-smaller-3 = {CAPITALIZE(THE($user))} burrows a little closer into all that warmth.
intimacy-react-size-much-smaller-1 = {CAPITALIZE(THE($user))} curls into {THE($target)}, tiny and treasured.
intimacy-react-size-much-smaller-2 = {CAPITALIZE(THE($user))} goes pliant in {THE($target)}'s big hands with a happy sigh.
intimacy-react-size-tiny-1 = {CAPITALIZE(THE($user))} clings to whatever part of {THE($target)} is nearest, utterly delighted.
intimacy-react-size-bigger-1 = {CAPITALIZE(THE($user))} rumbles contentedly, curling protectively around {THE($target)}.
intimacy-react-size-bigger-2 = {CAPITALIZE(THE($user))} gazes down at {THE($target)} with soft, fond eyes.
intimacy-react-size-bigger-3 = {CAPITALIZE(THE($user))} holds {THE($target)} a little closer, careful of {POSS-ADJ($user)} own strength.
intimacy-react-size-much-bigger-1 = {CAPITALIZE(THE($user))} shivers, undone by someone so much smaller.
intimacy-react-size-much-bigger-2 = {CAPITALIZE(THE($user))} cradles {THE($target)} like something precious.
intimacy-react-size-huge-1 = {CAPITALIZE(THE($user))} lets out a deep, rumbling sigh that {THE($target)} can feel all over.

## Climax ($user climaxes)

intimacy-climax-bigger-1 = {CAPITALIZE(THE($user))} shudders over {THE($target)} with a deep, rumbling groan, holding {OBJECT($target)} tight through every wave.
intimacy-climax-bigger-2 = {CAPITALIZE(THE($user))} comes undone, wrapping {THE($target)} up in {POSS-ADJ($user)} arms as it crashes through {OBJECT($user)}.
intimacy-climax-much-bigger-1 = {CAPITALIZE(THE($user))} trembles all over with a deep, shaking groan, curled protectively around {THE($target)}.
intimacy-climax-smaller-1 = {CAPITALIZE(THE($user))} cries out and clings to {THE($target)}'s bigger frame as it washes over {OBJECT($user)}.
intimacy-climax-smaller-2 = {CAPITALIZE(THE($user))} comes apart in {THE($target)}'s arms, held safe through every shudder.
intimacy-climax-much-smaller-1 = {CAPITALIZE(THE($user))} trembles from head to toe against {THE($target)}, gasping {THE($target)}'s name.

## Turning the partner around ($user turns $target)

intimacy-turn-away-heavier-1 = {CAPITALIZE(THE($user))} turns {THE($target)} around with one easy motion.
intimacy-turn-away-much-heavier-1 = {CAPITALIZE(THE($user))} spins {THE($target)} around as if {SUBJECT($target)} weighed nothing.
intimacy-turn-away-lighter-1 = {CAPITALIZE(THE($user))} tugs at {THE($target)}'s hips until {THE($target)} obligingly turns around.
intimacy-turn-away-much-lighter-1 = {CAPITALIZE(THE($user))} pushes at {THE($target)}'s hip with both hands, and {THE($target)} turns around for {OBJECT($user)}, grinning.
intimacy-turn-face-heavier-1 = {CAPITALIZE(THE($user))} turns {THE($target)} back around to face {OBJECT($user)}, easy as anything.
intimacy-turn-face-much-heavier-1 = {CAPITALIZE(THE($user))} lifts {THE($target)} and sets {OBJECT($target)} down again facing {OBJECT($user)}.
intimacy-turn-face-lighter-1 = {CAPITALIZE(THE($user))} tugs {THE($target)} back around to face {OBJECT($user)}, and {THE($target)} lets {REFLEXIVE($target)} be turned.
intimacy-turn-face-much-lighter-1 = {CAPITALIZE(THE($user))} tugs and tugs until {THE($target)} turns around, laughing at the effort.

## Why a position isn't possible: plain versions by axis

intimacy-blocked-size-self-overall-small = You're too small next to {THE($target)} for this.
intimacy-blocked-size-self-overall-big = You're too big next to {THE($target)} for this.
intimacy-blocked-size-self-height-small = You're too short next to {THE($target)} for this.
intimacy-blocked-size-self-height-big = You're too tall next to {THE($target)} for this.
intimacy-blocked-size-self-weight-small = You're too light next to {THE($target)} for this.
intimacy-blocked-size-self-weight-big = You're too heavy next to {THE($target)} for this.
intimacy-blocked-size-partner-overall-small = {CAPITALIZE(THE($target))} is too small next to you for this.
intimacy-blocked-size-partner-overall-big = {CAPITALIZE(THE($target))} is too big next to you for this.
intimacy-blocked-size-partner-height-small = {CAPITALIZE(THE($target))} is too short next to you for this.
intimacy-blocked-size-partner-height-big = {CAPITALIZE(THE($target))} is too tall next to you for this.
intimacy-blocked-size-partner-weight-small = {CAPITALIZE(THE($target))} is too light next to you for this.
intimacy-blocked-size-partner-weight-big = {CAPITALIZE(THE($target))} is too heavy next to you for this.

## Why a position isn't possible: the positions' own reasons ($target is always the partner)

intimacy-size-lap-self = {CAPITALIZE(THE($target))} is far too big to sit in your lap.
intimacy-size-lap-partner = You're far too big to sit in {THE($target)}'s lap.
intimacy-size-astride-self = {CAPITALIZE(THE($target))} is far too small for you to sit on like that.
intimacy-size-astride-partner = You're far too small for {THE($target)} to sit on like that.
intimacy-size-ontop-self = {CAPITALIZE(THE($target))} is far too small for you to lie on. Try caging {OBJECT($target)} beneath you instead.
intimacy-size-ontop-partner = You're far too small for {THE($target)} to lie on. {CAPITALIZE(SUBJECT($target))} could cage you beneath {OBJECT($target)} instead.
intimacy-size-allfours-self = {CAPITALIZE(THE($target))} is far too tall for you to reach from behind like that.
intimacy-size-allfours-partner = You're far too tall for {THE($target)} to reach from behind like that.
intimacy-size-toptotail-self = Your heights are too different to line up head to toe.
intimacy-size-toptotail-partner = Your heights are too different to line up head to toe.
intimacy-size-lift-self = You're not big enough to hold {THE($target)} up.
intimacy-size-lift-partner = {CAPITALIZE(THE($target))} isn't big enough to hold you up.
intimacy-size-ontheshoulders-self = You'd need to be a good deal heavier than {THE($target)} to carry {OBJECT($target)} on your shoulders.
intimacy-size-ontheshoulders-partner = {CAPITALIZE(THE($target))} would need to be a good deal heavier than you to carry you on {POSS-ADJ($target)} shoulders.
intimacy-size-upsidedown-self = You'd need to be much heavier than {THE($target)} to hold {OBJECT($target)} upside down.
intimacy-size-upsidedown-partner = {CAPITALIZE(THE($target))} would need to be much heavier than you to hold you upside down.
intimacy-size-upsidedown-height-self = You'd need to be taller than {THE($target)} to hold {OBJECT($target)} upside down.
intimacy-size-upsidedown-height-partner = {CAPITALIZE(THE($target))} would need to be taller than you to hold you upside down.
intimacy-size-eyetoeye-self = You'd need to stand far taller than {THE($target)} for kneeling to bring you eye to eye.
intimacy-size-eyetoeye-partner = {CAPITALIZE(THE($target))} would need to stand far taller than you for this.
intimacy-size-onfeet-self = You'd need to be taller and heavier than {THE($target)} to dance {OBJECT($target)} around on your feet.
intimacy-size-onfeet-partner = {CAPITALIZE(THE($target))} would need to be taller and heavier than you to dance you around on {POSS-ADJ($target)} feet.
intimacy-size-knee-self = You'd need to be much bigger than {THE($target)} for {OBJECT($target)} to perch on one knee.
intimacy-size-knee-partner = You'd need to be much smaller than {THE($target)} to perch on {POSS-ADJ($target)} knee.
intimacy-size-thigh-self = You'd need to be a good deal bigger than {THE($target)} for {OBJECT($target)} to ride your thigh.
intimacy-size-thigh-partner = You'd need to be a good deal smaller than {THE($target)} to ride {POSS-ADJ($target)} thigh.
intimacy-size-chest-self = You'd need to be much bigger than {THE($target)} for {OBJECT($target)} to stretch out on your chest.
intimacy-size-chest-partner = You'd need to be much smaller than {THE($target)} to stretch out on {POSS-ADJ($target)} chest.
intimacy-size-caged-self = You'd need to be much bigger than {THE($target)} to cage {OBJECT($target)} beneath you.
intimacy-size-caged-partner = You'd need to be much smaller than {THE($target)} to be caged beneath {OBJECT($target)}.
intimacy-size-cupped-self = You'd need to be enormous next to {THE($target)} to hold {OBJECT($target)} in your hands. Size serums might help.
intimacy-size-cupped-partner = You'd need to be tiny next to {THE($target)} to fit in {POSS-ADJ($target)} hands. Size serums might help.

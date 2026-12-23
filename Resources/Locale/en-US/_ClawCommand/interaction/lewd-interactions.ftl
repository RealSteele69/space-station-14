## Claw Command - ported from Panta-Rhei.

reagent-name-cum = cum
reagent-desc-cum = A sticky cloudy-white liquid.
reagent-name-nat-lube = natural lubricant
reagent-desc-nat-lube = A slick, clear-ish fluid. Very slippery underfoot.

interaction-LewdSpillPenis-name = Cum (on the floor)
interaction-LewdSpillPenis-description = Finish yourself off. Needs your lower body uncovered. Each time releases most of what you have left; it refills slowly.
# User == Target
interaction-LewdSpillPenis-delayed-self-popup = You are trying to cum...
interaction-LewdSpillPenis-success-self-popup = You cum, spilling a white substance onto the floor!
# Others
interaction-LewdSpillPenis-delayed-others-popup = {CAPITALIZE(THE($user))} looks like {SUBJECT($user)} {CONJUGATE-BE($user)} about to cum...
interaction-LewdSpillPenis-success-others-popup = {CAPITALIZE(THE($user))} cums, splashing something onto the floor!

interaction-LewdSpillVagina-name = Climax (on the floor)
interaction-LewdSpillVagina-description = Finish yourself off. Needs your lower body uncovered. Each time releases most of what you have left; it refills slowly.
# User == Target
interaction-LewdSpillVagina-delayed-self-popup = You are trying to reach climax...
interaction-LewdSpillVagina-success-self-popup = You climax, spilling your juices onto the floor!
# Others
interaction-LewdSpillVagina-delayed-others-popup = {CAPITALIZE(THE($user))} looks like {SUBJECT($user)} {CONJUGATE-BE($user)} about to climax...
interaction-LewdSpillVagina-success-others-popup = {CAPITALIZE(THE($user))} climaxes, splashing something onto the floor!

## Fluid reservoir (only shown to yourself)

lewd-release-drained = You try, but you're completely drained. Give it some time.

lewd-fullness-penis-drained = You feel completely drained.
lewd-fullness-penis-almost-drained = You feel almost drained.
lewd-fullness-penis-half-empty = You feel about half empty.
lewd-fullness-penis-mostly-full = You feel mostly refilled.
lewd-fullness-penis-pent-up = You feel fully pent up.

lewd-fullness-vagina-drained = You feel completely spent.
lewd-fullness-vagina-almost-drained = You feel almost spent.
lewd-fullness-vagina-half-empty = You feel about halfway recovered.
lewd-fullness-vagina-mostly-full = You feel mostly recovered.
lewd-fullness-vagina-pent-up = You feel fully pent up.

## Fertility

reagent-name-fecundine = fecundine
reagent-desc-fecundine = A potent compound found in breedshrooms. While it's in your system, your body makes its intimate fluids four times as fast.

entity-effect-guidebook-boost-lewd-regen =
    { $chance ->
        [1] Makes
        *[other] make
    } the metabolizer's intimate fluids refill {$multiplier} times as fast

trait-fertile-name = Fertile
trait-fertile-desc = Your body refills its intimate fluids twice as fast as normal.
trait-hyper-fertile-name = Hyper Fertile
trait-hyper-fertile-desc = Your body refills its intimate fluids four times as fast as normal.

## Splatter examine

lewd-splatter-examine-trace = There's just a faint, dried-in trace of {$fluid} here.
lewd-splatter-examine-small = There's a small splatter of {$fluid} here.
lewd-splatter-examine-medium = There's a sizeable splatter of {$fluid} here.
lewd-splatter-examine-large = There's a big, messy splatter of {$fluid} here.
lewd-splatter-examine-pool = There's a whole pool of {$fluid} here.

## Reagents

reagent-name-morphogenic-base = morphogenic base
reagent-desc-morphogenic-base = An unstable precursor that makes living tissue receptive to rescaling. Useless on its own.
reagent-name-growth-serum = growth serum
reagent-desc-growth-serum = Makes whoever has it in their bloodstream grow noticeably larger. The effect lasts until reversed.
reagent-name-shrinking-serum = shrinking serum
reagent-desc-shrinking-serum = Makes whoever has it in their bloodstream shrink noticeably smaller. The effect lasts until reversed.

pill-label-growth-serum-5u = growth serum 5u
pill-label-shrinking-serum-5u = shrinking serum 5u

entity-effect-guidebook-adjust-size =
    { $chance ->
        [1] { $deltasign ->
                [1] Grows
                *[-1] Shrinks
            }
        *[other] { $deltasign ->
                [1] grow
                *[-1] shrink
            }
    } the metabolizer by {NATURALFIXED($amount, 1)}% of normal size, up to {$limit}%

## Examine

size-manipulated-examine-huge = [color=#48dc60]{CAPITALIZE(SUBJECT($target))} {CONJUGATE-BE($target)} enormous, far bigger than normal![/color]
size-manipulated-examine-large = [color=#48dc60]{CAPITALIZE(SUBJECT($target))} {CONJUGATE-BE($target)} bigger than normal.[/color]
size-manipulated-examine-small = [color=#ec56d6]{CAPITALIZE(SUBJECT($target))} {CONJUGATE-BE($target)} smaller than normal.[/color]
size-manipulated-examine-tiny = [color=#ec56d6]{CAPITALIZE(SUBJECT($target))} {CONJUGATE-BE($target)} tiny, far smaller than normal![/color]

## Size ray

size-ray-mode-grow = grow
size-ray-mode-shrink = shrink
size-ray-mode-restore = restore

size-ray-mode-set = Mode set to {$mode}.
size-ray-strength-set = Strength set to {$percent}%.
size-ray-verb-strength = {$percent}% per zap

size-ray-examine-mode = It is set to [color={$color}]{$mode}[/color].
size-ray-examine-strength = Strength: [color=yellow]{$percent}%[/color] of normal size per zap.
size-ray-examine-charges = It has enough charge for [color=yellow]{$count}[/color] { $count ->
        [1] zap
        *[other] zaps
    } at this setting.

size-ray-aim-self = You point the size ray at yourself and start charging it ({$mode})...
size-ray-aim-user = You aim the size ray at {THE($target)} and start charging it ({$mode})... hold still!
size-ray-aim-target = {CAPITALIZE(THE($user))} aims a humming ray gun at you! Hold still...

size-ray-fail-self = The safety interlock won't let you point it at yourself.
size-ray-fail-max = {CAPITALIZE(THE($target))} can't get any bigger.
size-ray-fail-min = {CAPITALIZE(THE($target))} can't get any smaller.
size-ray-fail-normal = {CAPITALIZE(THE($target))} {CONJUGATE-BE($target)} already normal size.

size-ray-result-grow-self = You grow! You are now {$size}% of your normal size.
size-ray-result-grow-user = {CAPITALIZE(THE($target))} grows! Now {$size}% of normal size.
size-ray-result-grow-target = {CAPITALIZE(THE($user))} zaps you and you grow bigger!
size-ray-result-shrink-self = You shrink! You are now {$size}% of your normal size.
size-ray-result-shrink-user = {CAPITALIZE(THE($target))} shrinks! Now {$size}% of normal size.
size-ray-result-shrink-target = {CAPITALIZE(THE($user))} zaps you and you shrink smaller!
size-ray-result-restore-self = You snap back to your normal size.
size-ray-result-restore-user = {CAPITALIZE(THE($target))} snaps back to normal size.
size-ray-result-restore-target = {CAPITALIZE(THE($user))} zaps you and you snap back to your normal size.

## Research

research-technology-size-manipulation = Size Manipulation

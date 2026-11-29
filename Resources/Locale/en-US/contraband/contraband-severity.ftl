contraband-examine-text-Minor =
    { $type ->
        *[item] [color={$color}]This item is considered minor contraband.[/color]
        [reagent] [color={$color}]This reagent is considered minor contraband.[/color]
    }

contraband-examine-text-Restricted =
    { $type ->
        *[item] [color={$color}]This item is departmentally restricted.[/color]
        [reagent] [color={$color}]This reagent is departmentally restricted.[/color]
    }

contraband-examine-text-Restricted-department =
    { $type ->
        *[item] [color={$color}]This item is restricted to {$departments}, and may be considered contraband.[/color]
        [reagent] [color={$color}]This reagent is restricted to {$departments}, and may be considered contraband.[/color]
    }

contraband-examine-text-Major =
    { $type ->
        *[item] [color={$color}]This item is considered major contraband.[/color]
        [reagent] [color={$color}]This reagent is considered major contraband.[/color]
    }
#Far Horizons - Start - Changed to make faction neutral
contraband-examine-text-GrandTheft =
    { $type ->
        *[item] [color={$color}]This item is a highly valuable target for insurgents![/color]
        [reagent] [color={$color}]This reagent is a highly valuable target for insurgents![/color]
    }
#Far Horizons - End
contraband-examine-text-Highly-Illegal =
    { $type ->
        *[item] [color={$color}]This item is highly illegal contraband![/color]
        [reagent] [color={$color}]This reagent is highly illegal contraband![/color]
    }
#Far Horizons - Start - Changed to make faction neutral
contraband-examine-text-Syndicate =
    { $type ->
        *[item] [color={$color}]This item is highly illegal insurgent contraband![/color]
        [reagent] [color={$color}]This reagent is highly illegal insurgent contraband![/color]
    }
#Far Horizons - End
contraband-examine-text-Magical =
    { $type ->
        *[item] [color={$color}]This item is highly illegal magical contraband![/color]
        [reagent] [color={$color}]This reagent is highly illegal magical contraband![/color]
    }

contraband-examine-text-avoid-carrying-around = [color=red][italic]You probably want to avoid visibly carrying this around without a good reason.[/italic][/color]
contraband-examine-text-in-the-clear = [color=green][italic]You should be in the clear to visibly carry this around.[/italic][/color]

contraband-examinable-verb-text = Legality
contraband-examinable-verb-message = Check legality of this item.

contraband-department-plural = {$department}
contraband-job-plural = {MAKEPLURAL($job)}

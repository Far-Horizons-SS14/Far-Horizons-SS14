preset-not-correct-faction = Can't start {$presetName}. Requires {$factionRequired} faction but {$factionCurrent} is selected.

game-ticker-get-info-text = Hi and welcome to [color=white]Space Station 14![/color]
                            The current round is: [color=white]#{$roundId}[/color]
                            The current player count is: [color=white]{$playerCount}[/color]
                            The current faction is: [color={$factionColor}]{$factionName}[/color]
                            {$mapText}: [color=white]{$mapName}[/color]
                            The current game mode is: [color=white]{$gmTitle}[/color]
                            >[color=yellow]{$desc}[/color]
game-ticker-get-info-preround-text = Hi and welcome to [color=white]Space Station 14![/color]
                            The current round is: [color=white]#{$roundId}[/color]
                            The current player count is: [color=white]{$playerCount}[/color] ([color=white]{$readyCount}[/color] {$readyCount ->
                                [one] is
                                *[other] are
                            } ready)
                            The current faction is: [color={$factionColor}]{$factionName}[/color]
                            {$mapText}: [color=white]{$mapName}[/color]
                            The current game mode is: [color=white]{$gmTitle}[/color]
                            >[color=yellow]{$desc}[/color]

game-ticker-get-info-map-singular = The current map is
game-ticker-get-info-map-plural = The current maps are
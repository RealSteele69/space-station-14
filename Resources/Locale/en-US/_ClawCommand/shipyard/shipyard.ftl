## Shipyard console

shipyard-console-menu-title = Shipyard
shipyard-console-id-slot = ID card
shipyard-console-balance-label = Balance:
shipyard-console-deed-label = Ship deed:
shipyard-console-appraisal-label = Sells for:
shipyard-console-no-bank = No account
shipyard-console-deed-none = None
shipyard-console-no-value = -
shipyard-console-insert-id = Insert ID
shipyard-console-eject-id = Eject ID
shipyard-console-sell-button = Sell ship
shipyard-console-save-button = Save to storage
shipyard-console-catalogue-label = Ships for sale
shipyard-console-search-placeholder = Search ships
shipyard-console-menu-size-label = Size: {""}
shipyard-console-menu-class-label = Class: {""}
shipyard-console-menu-engine-label = Engine: {""}
shipyard-console-vessel-info = {$size} - {$description}
shipyard-console-price-free = Free
shipyard-console-purchase-button = Buy
shipyard-console-purchase-no-access = No access
shipyard-console-guidebook = Info
shipyard-console-no-vessels = No ships match.
shipyard-console-notice-insert-id = Insert your ID card to buy, sell or bring out a ship.
shipyard-console-notice-voucher = Voucher inserted: listed ships are free.
shipyard-console-notice-has-deed = This ID already holds a ship deed: one ship per ID.

shipyard-console-saved-label = Your saved ships
shipyard-console-saved-help = Saved ships wait here between rounds. Bring one out onto the ID in the slot.
shipyard-console-storage-count = {$count}/{$max} stored
shipyard-console-no-saved = No saved ships yet. Save a ship you own while it is docked here.
shipyard-console-saved-info = Saved {$date} UTC - worth {$value} - costs {$cost} to bring out
shipyard-console-load-button = Bring out
shipyard-console-delete-button = Delete
shipyard-console-delete-confirm = Really delete?

shipyard-console-register-label = Docked ships without an owner
shipyard-console-register-help = Built your own ship, or towed in a wreck? Register it onto the ID in the slot to own it and keep it between rounds. Registered ships sell for nothing.
shipyard-console-register-button = Register
shipyard-console-register-invalid = That ship can't be registered.
shipyard-console-register-occupied = {$name} is aboard that ship. Only empty ships can be registered.
shipyard-console-register-success = {$ship} is now registered to this ID.
shipyard-console-register-default-name = Unnamed ship

## Shipyard console messages

shipyard-console-no-idcard = Insert an ID card first.
shipyard-console-already-deeded = That ID already holds a ship deed.
shipyard-console-permission-denied = Access denied.
shipyard-console-invalid-vessel = That ship isn't for sale here.
shipyard-console-insufficient-funds = Not enough money: it costs {$cost}.
shipyard-console-load-failed = The ship could not be delivered. You were not charged.
shipyard-console-no-voucher-redemptions = This voucher is used up.
shipyard-console-invalid-voucher-type = This voucher isn't for this shipyard.
shipyard-console-no-deed = That ID holds no ship deed.
shipyard-console-no-ship-found = The ship on this deed no longer exists.
shipyard-console-sale-not-docked = The ship must be docked to this station to sell it.
shipyard-console-sale-organic-aboard = {$name} is still aboard.
shipyard-console-sale-not-owner = Only the ship's owner can sell it.
shipyard-console-fallback-prevent-sale = Something aboard can't be sold.
shipyard-console-save-not-owner = Only the ship's owner can save it.
shipyard-console-save-not-docked = The ship must be docked to this station to save it.
shipyard-console-save-someone-aboard = {$name} is still aboard. Everyone must leave the ship first.
shipyard-console-save-cash-aboard = There is cash aboard. Cash doesn't keep between shifts: take it off and deposit it at an ATM first.
shipyard-console-save-storage-full = Your ship storage is full ({$max} ships). Delete one first.
shipyard-console-save-failed = The ship could not be saved. It is still docked here; loose items aboard may have been cleared.
shipyard-console-save-success = {$ship} was saved to your storage.
shipyard-console-load-missing = That saved ship isn't in your storage.
shipyard-console-delete-success = {$ship} was deleted from your storage.

## Radio

shipyard-console-docking = {$owner} brought the {$vessel} in. It is docked or holding nearby.
shipyard-console-docking-secret = An unregistered ship has entered the area.
shipyard-console-leaving = {$owner}'s ship {$vessel} was handed in by {$player}.
shipyard-console-leaving-secret = An unregistered ship has left the area.

## Deeds

shuttle-deed-examine = It carries the deed to the ship [color=#43ccb5]{$name}[/color].

## Filters

shipyard-console-size-all = All
shipyard-console-size-micro = Micro
shipyard-console-size-small = Small
shipyard-console-size-medium = Medium
shipyard-console-size-large = Large
shipyard-console-class-all = All
shipyard-console-class-capital = Capital
shipyard-console-class-detainment = Detainment
shipyard-console-class-detective = Detective
shipyard-console-class-fighter = Fighter
shipyard-console-class-patrol = Patrol
shipyard-console-class-pursuit = Pursuit
shipyard-console-class-expedition = Expedition
shipyard-console-class-scrapyard = Scrapyard
shipyard-console-class-salvage = Salvage
shipyard-console-class-science = Science
shipyard-console-class-cargo = Cargo
shipyard-console-class-chemistry = Chemistry
shipyard-console-class-botany = Botany
shipyard-console-class-engineering = Engineering
shipyard-console-class-atmospherics = Atmospherics
shipyard-console-class-mercenary = Mercenary
shipyard-console-class-medical = Medical
shipyard-console-class-civilian = Civilian
shipyard-console-class-kitchen = Kitchen
shipyard-console-class-syndicate = Syndicate
shipyard-console-class-pirate = Pirate
shipyard-console-engine-all = All
shipyard-console-engine-ame = AME
shipyard-console-engine-teg = TEG
shipyard-console-engine-supermatter = Supermatter
shipyard-console-engine-tesla = Tesla
shipyard-console-engine-singularity = Singularity
shipyard-console-engine-solar = Solar
shipyard-console-engine-rtg = RTG
shipyard-console-engine-apu = APU
shipyard-console-engine-welding = Welding fuel
shipyard-console-engine-plasma = Plasma
shipyard-console-engine-uranium = Uranium
shipyard-console-engine-bananium = Bananium
shipyard-console-engine-nuclear = Nuclear

## Admin commands

cmd-shipyard-not-on-grid = Stand on a grid first: the ship arrives next to it.

cmd-shipyard_spawn-desc = Spawns a catalogue ship next to the grid you're on, with no owner.
cmd-shipyard_spawn-help = Usage: shipyard_spawn <vessel id>
cmd-shipyard_spawn-hint = vessel id
cmd-shipyard_spawn-bad-vessel = Unknown vessel.
cmd-shipyard_spawn-failed = The ship failed to load.
cmd-shipyard_spawn-done = Spawned {$vessel} as {$ship}.

cmd-shipsaves-desc = Lists a player's saved ships. Works while they are offline.
cmd-shipsaves-help = Usage: shipsaves <username or user id>
cmd-shipsaves-none = {$name} has no saved ships.
cmd-shipsaves-line = {$id}: {$name}, saved {$date} UTC, worth {$value}, {$bytes} bytes

cmd-shipsave-not-found = No such player or saved ship.

cmd-shipsave_delete-desc = Deletes one of a player's saved ships for good.
cmd-shipsave_delete-help = Usage: shipsave_delete <username or user id> <save id>
cmd-shipsave_delete-done = Deleted saved ship {$id}.

cmd-shipsave_spawn-desc = Spawns a copy of a player's saved ship next to your grid, without an owner and without taking it out of storage.
cmd-shipsave_spawn-help = Usage: shipsave_spawn <username or user id> <save id>

cmd-saveship-desc = Saves an owned ship into its owner's storage and removes it from the round. Move people off it first.
cmd-saveship-help = Usage: saveship <ship grid entity>
cmd-saveship-bad-grid = That isn't an entity.
cmd-saveship-no-owner = That grid isn't an owned ship.
cmd-saveship-failed = The ship could not be saved.
cmd-saveship-done = Saved {$name} as {$id}.

## Ship restrictions

ship-restriction-construction-denied = Player ships are civilian: this can't be built aboard (no weapons, armour, tools, chemistry, botany or science gear, and no walls stronger than reinforced).
ship-restriction-anchor-denied = Player ships are civilian: this can't be fitted here.
shipyard-pinpointer-name = ship pinpointer ({$ship})

## Ship operation limits
shipyard-console-cooldown = Buying, loading, storing and selling ships is limited so the server isn't flooded. You can do another in {$seconds} seconds.
shipyard-console-busy = The shipyard is busy with another ship. Try again in {$seconds} seconds.


# The nav map beacon on the shipyard docking piers.
station-beacon-shipyard-docks = Shipyard Docks

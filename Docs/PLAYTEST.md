# Playtest: hints, helpers, warning, coins and sizes

Open the project with Unity **6000.5.6f1** and open `Assets/Scenes/Main.unity`. Press Play,
click once inside the Game view, then use these keys (Editor and development builds only):

| Key | What it shows |
|---|---|
| 1, 2, 3 | First hint: words, picture, ghost dessert. Pressing one shows the hint again. |
| 4 | The original two bottom buttons |
| 5 | Sale reward: every third sale clears the small desserts |
| 6 | Two big icons: shake (10 coins), clear small (20 coins) |
| 7 | One big button (20 coins), only while the box is nearly full |

The last keys pressed are saved in `Assets/PanDulce/Config/Tuning.asset`.

## Look for

- The hint fades after the first merge and stays gone after "Play again".
- A dropped dessert falls exactly where it was drawn.
- No red line while there is room. Then "Box is almost full", then "Too full! 2, 1".
- Selling: dots fill around the dessert, "Sold! +8" at the counter, coins fly to the coin
  chip, and the number goes up as they land.
- The five desserts look clearly different: flat mochi, tall purin, oval melon pan, round
  donut, wide roll cake. They should touch where they look like they touch, and turn
  themselves upright. To change a shape, edit Box Shape in `Config/Pastries.asset` (1, 1 = round).

## Not checked in Unity yet

The Core tests pass outside Unity and the runtime scripts compile against stand-in libraries.
Nothing here has run in the Unity Editor. Please also run Window > General > Test Runner >
EditMode, which includes the tests that need Unity.

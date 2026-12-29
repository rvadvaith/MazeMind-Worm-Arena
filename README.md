# MazeMind: Worm Arena — Round & Respawn Update

Unity project (C#). Open with Unity 6, then open `Assets/MazeMindArena.unity` or use `MazeMind > Create Playable Arena Scene` if the scene is missing.

## Updated gameplay
- Choose a 1, 2, 3, or 5 minute round from the main menu.
- The arena is capped at 8 total worms (you + 7 AI rivals). Only the eliminated worm respawns; the other worms keep playing. The player score resets to zero after respawning.
- Food is the supplied frog image from `Assets/Resources/FrogFood.png`, rendered as a transparent flat texture rather than a dot. There are at most 10 food items in the arena; after food is eaten, the game waits 2 seconds and then fills the missing slots until there are 10 again.
- All worms compete for the same food and score points by eating snacks.
- The round ends when the timer expires; the highest-scoring worm wins.
- AI worms continue to use the project's A*-assisted food-seeking behaviour.

## Controls
- Mouse: steer
- Hold Space: boost
- R: restart after the round ends
- Esc: quit

Note: This source update has not been run in the Unity Editor in this environment. If Unity reports a compilation error, inspect the first red Console entry.


### Frog orientation fix
The frog pickup is now an upright 2D billboard that faces the active camera, floats slightly above the arena floor, and uses a larger scale for readability. The pickup trigger is enlarged to match the visible sprite.

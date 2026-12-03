BLOOP - BUILD SIZE CHANGES FOR iOS_Xcode_3_18 (2026-12-02)
Nothing was deleted. No texture, compression, quality, code-stripping or shader setting was changed.
Based on Optimization_Notes_3.12.txt (items S1 and S2).

1. BUILD SCENE LIST (S1)
   Before: 18 scenes (JourneyMenu, MainUi, 3, 3.1-3.6, 3.10-3.13, MainScene prop camera / 1 / 2 / 4, TutorialTrialMonument2).
   Now:    3 scenes - JourneyMenu (menu), MainScene prop camera 3.15 (the game), MainScene prop camera 3.13 tutorial (HOW TO PLAY).
           The game only ever opens these three; the others still shipped everything they referenced (~535 MB).
   UNDO:   Unity > Tools > Build Scenes > Restore Saved List
           (reads BuildScenes_saved_before_3_15.txt; raw copy of the old settings file: EditorBuildSettings_before_3_15_build.asset.bak).
           With 3.15 out of the list the menu launches 3.12 again (GameLaunchRequest.PlayScene).

2. Keeper_2.mat (S2)
   Assets/Resources/HouseVariantKeepers/Keeper_2.mat only exists so the ChasmFogHouseLit shader variants ship (no code loads it,
   no scene uses it). Its 4 texture slots pointed at three 4096x4096 Arch_01 textures (~64 MB in every build, used by nothing
   else in the build). They now point at T_Heech_HairGradient (4x64, already in the build). Keywords unchanged
   (_METALLICSPECGLOSSMAP, _NORMALMAP) -> the same shader variants ship. The Arch_01 textures themselves are untouched.
   UNDO:   copy Keeper_2.mat.before_3_18_build.bak (project folder) over Assets/Resources/HouseVariantKeepers/Keeper_2.mat
           (keep the .meta), then let Unity reimport.

RESULT: Data folder 818 MB (3_17) -> 283 MB (scene list) -> 219 MB (+ Keeper_2). Zip 786 MB (3_17) -> 357 MB (3_18).

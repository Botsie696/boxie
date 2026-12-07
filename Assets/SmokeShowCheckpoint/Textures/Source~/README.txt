SmCars.png - the Smoke Show car atlas (2048 x 1024, straight alpha), made from the user's five car posters (the .jpg files here):
  m2.jpg      white M2 drifting (blue swirl poster)          -> card 0
  m4.jpg      orange M4 from the front (speed-burst poster)  -> card 1
  supra.jpg   orange Supra A90 with flames                   -> card 2
  gtr.jpg     pink GT-R with purple smoke                    -> card 3
  muscle.jpg  yellow muscle car (comic street)               -> card 4
Recipe (Node, run from a folder with @imgly/background-removal-node and @napi-rs/canvas installed):
  cut.mjs   background removal per poster
  cars.mjs  per-car polygon masks, LOGOS PAINTED OUT (hood roundels, kidney M, bumper / C-pillar badges, Toyota + Nissan
            badges, the muscle car's banner and side sticker) and replaced by a generic lightning-bolt badge / navy strip /
            star sticker, then the shelf pack + SmCars.json (rects, aspect, wheel / light / exhaust anchors used by
            SmBackdrop.shader and SmokeShowController.cs)
This folder ends in ~ so Unity never imports it (nothing here ships).

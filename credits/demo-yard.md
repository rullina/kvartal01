# Courtyard 01‑B · rullina/kvartal01

All CourtyardNiva assets already exist in rullina/kvartal01 at [610c445](https://github.com/rullina/kvartal01/tree/610c445122d4c872122ee41a1b73efd75d447bba). Source files, notices and credits are preserved. No new packages.

| Asset | Source and author | Use |
|---|---|---|
| Asphalt024C road, Grass004 lawn, Metal041B metal | [District map pairs](../assets/env/tex), [Lennart Demes, ambientCG](district.md) | CC0 1.0. Build inverts alpha from roughness to smoothness. Normals import locally. |
| Masonry, concrete, paving, tree crowns, bark, bench, Kloofendal | [Courtyard geometry and URP materials](../unity/Kvartal01/Assets/Kvartal/VisualDemo), [sources and licenses](visual-demo.md) | Project models. CC0 1.0 maps by Lennart Demes, bench by Kirill Sannikov and HDRI by Greg Zaal. |
| Buildings, entrances, garage, utility shelter, bin with blocks and lamp, substation, heating pipes, carpet rack, PO-2 fence, door 203, desk and chairs | [Steps01_13](../unity/Kvartal01/Assets/Kvartal/Environment/Steps01_13) and [catalog](../docs/unity/environment-assets-catalog.md), [Gemini and ChatGPT](district.md) | Project originals. Interior uses `corridor2f_door_block_203`, `corridor2f_door_leaf_pivot0_v2` and `room203_school_desk_chair_set_v2`. Sections grouped by material. |
| Sky, lighting and face UV projection | rullina/kvartal01, [DaylightSky and SandboxBoxUV from #136](https://github.com/rullina/kvartal01/tree/ddae77fae4d213b8437d484f593d2d499b1d35a2/unity/Kvartal01/Assets/Kvartal/Scenes/Sandbox) | DemoYard shader name, lighting tuned to building height, editor UV unwrap. |
| Layout, extra facades, dispatch booth, asphalt wear and Niva contact shadow | rullina/kvartal01, 01‑B, Codex, [DemoYard](../unity/Kvartal01/Assets/Kvartal/DemoYard) | For the owner's personal project. |

Asphalt024C on the drive and PavingStones138 on the walkway replace full-width paving from #136. Catalog concrete blocks and bin provide realistic cover dimensions and a lamp mount. The old district's third-party bin was unnecessary.

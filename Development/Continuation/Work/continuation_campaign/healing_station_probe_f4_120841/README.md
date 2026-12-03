# Frozen F4 healing probe from genuine120841

Exact parent SHA1df66fd2a9c7f6a95e3f2970865d3f0370a73618a6f1783de4443c6fd912aff8 is enforced in both preparation and runtime. All native station/health/charge/boss/shield assertions, grounding, stairs descent, no-fire/no-auto-H/no-save behavior match the prior generic F4 candidate. The original generic source remains frozen.

Parent has HP100,3carried charges, bossactive6600 with drones0/0/0/166, and an airborne saved Y4.309. Strict native Continue must match before the neutral grounding wait; then a real ongoing attack must create damage within18seconds. The inherited physical stair descent is required if still on the upper level. Never move or damage the player through fixtures.

Prepare60second segment (hard driver78s),65second probe stage, owned Editor180s unchanged. Use root_qa_helpers/run_healing_f4_120841_ready_v5.py. Root must snapshot owner state and install the exact parent before the approved launcher; worker prepares without install. PASS writes no campaign checkpoint. Main campaign parent remains120841.

# Trigger callbacks

Check [pair eligibility](https://docs.unity.com/en-us/engine/<VERSION>/manual/physics-section/physics-overview/collision-section/collider-interactions/collider-types-interaction) including Rigidbody ownership through parents. Verify active 3D colliders, at least one trigger, body participation, convexity for mesh triggers and actual overlap in a simulated step. Two kinematic triggers qualify. Keep their intended motion. Check `MovePosition` or position writes instead of assuming velocity moves a kinematic body.

Check the Layer Collision Matrix, both sets of Collider and Rigidbody overrides, runtime ignores and pooled state. Distinguish entry, sustained overlap and removal. Verify the receiving GameObject and signature, e.g. `OnTriggerEnter(Collider other)`. Use Play Mode for callbacks. An Edit Mode overlap test proves geometry only.

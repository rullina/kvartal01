
func vec203(v: Vector3) -> Array:
	return [v.x,v.y,v.z]

func pose203(t: Transform3D) -> Array:
	return vec203(t.origin)+vec203(t.basis.x)+vec203(t.basis.y)+vec203(t.basis.z)

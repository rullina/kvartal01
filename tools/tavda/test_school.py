"""Offline checks for the school parcel cutter. No local map files required."""
import unittest

import numpy as np

from school import RING, crop, distances, meshes
from pack import frame, packet


class SchoolParcel(unittest.TestCase):
    def test_inside_preserves_attributes_and_winding(self):
        vertices = np.array([[0, 1, 0, 0], [1, 2, 0, 1], [0, 3, 1, 2]], dtype="<f4")
        origin = np.array([-1219, 35, -356])
        points, ids = crop(vertices, np.array([[2, 1, 0]]), origin)
        np.testing.assert_array_equal(points, vertices)
        np.testing.assert_array_equal(ids, [2, 1, 0])

    def test_neighbour_is_excluded(self):
        pts, ids = crop(np.eye(3), np.array([[0, 1, 2]]), np.zeros(3))
        self.assertFalse(len(pts) or len(ids))

    def test_clip_interpolates_height_and_uv(self):
        v = np.array([[-1500, 0, -600], [-900, 0, -600], [-1200, 0, 0]], dtype=float)
        v[:, 1] = v[:, 0] - 2*v[:, 2]
        pts, ids = crop(np.column_stack((v, v[:, 1]*.25)), np.array([[0, 1, 2]]), np.zeros(3))
        self.assertTrue(distances(pts, np.zeros(3)).min() > -.0001)
        self.assertEqual(len(ids), (len(RING)-2)*3)
        np.testing.assert_allclose(pts[:, 1], pts[:, 0] - 2*pts[:, 2], atol=.0002)
        np.testing.assert_allclose(pts[:, 3], pts[:, 1]*.25)

    def test_packet_roundtrip(self):
        v = np.eye(3, 8, dtype="<f4")
        part = ("test", [3, 2, 1], True, np.array([2, 0, 1]))
        src = packet([frame("school", 0, [0, 1, 2], 0, v, [part])])
        (name, feature, origin, vertices, parts), = meshes(src)
        self.assertEqual((name, feature), ("school", 0))
        np.testing.assert_array_equal(origin, [0, 1, 2])
        np.testing.assert_array_equal(vertices, v)
        self.assertEqual(parts[0][:3], part[:3])
        np.testing.assert_array_equal(parts[0][3].ravel(), part[3])


if __name__ == "__main__":
    unittest.main()

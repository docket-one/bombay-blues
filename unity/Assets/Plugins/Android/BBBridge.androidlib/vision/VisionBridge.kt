// SPDX-License-Identifier: GPL-3.0-only
// Bombay Blues, 2026-12-21. One detector per hand, one call per camera result.
package com.bombayblues.bridge

import dev.kurucan.vision.PinchDetector

class VisionBridge : PinchDetector.Sink {
    private val detector = PinchDetector(this)
    private val unused = FloatArray(10) // Unity owns aim and rendering.
    private var armed = false
    private var down = false
    private var closing = false

    fun clear() {
        detector.reset()
        armed = false
        closing = false
    }

    // 0 open, 1 closing, 2 held. Opening after loss cannot commit a click.
    fun sample(metric: Float, image: Float, confidence: Float): Int {
        // The monocular model can separate tips in depth even during contact.
        // Only use projected contact with strong evidence of a matching 3D pose.
        val gap = if (confidence >= .87f && metric < .80f) minOf(metric, image * .80f) else metric
        if (!armed && gap < .50f) return 0
        armed = true
        detector.update(unused, gap, 0f)
        return if (down) 2 else if (closing) 1 else 0
    }

    override fun onHand(tips: FloatArray, closeness: Float, depth: Float, palm: Float) {
        closing = closeness > .73f
    }
    override fun onPinchDown() { down = true }
    override fun onPinchUp() { down = false }
    override fun onHandLost() { armed = false }
}

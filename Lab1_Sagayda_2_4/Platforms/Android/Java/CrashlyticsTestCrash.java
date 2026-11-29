package com.studentcabinet.diagnostics;

// Debug-only: a native Java exception stays outside managed try/catch boundaries.
public final class CrashlyticsTestCrash {
    public static void start() {
        new Thread(() -> {
            throw new RuntimeException("LAB5-FIREBASE-TEST-CRASH");
        }, "Lab5 Firebase test crash").start();
    }
}

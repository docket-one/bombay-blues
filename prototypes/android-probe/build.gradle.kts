buildscript {
    dependencies {
        // AGP 9.1 wants Kotlin plugin 2.2.10; 2.2.21 is already on this machine, so pin it to build offline.
        classpath("org.jetbrains.kotlin:kotlin-gradle-plugin:2.2.21")
    }
}

plugins {
    id("com.android.application") version "9.1.0" apply false
}

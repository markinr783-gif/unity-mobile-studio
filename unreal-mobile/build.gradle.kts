plugins {
    id("com.android.application")
    id("org.jetbrains.kotlin.android")
}
android {
    namespace = "com.markin.unrealmobile"
    compileSdk = 35
    defaultConfig {
        applicationId = "com.markin.badthefauto.city"
        minSdk = 26
        targetSdk = 35
        versionCode = 26
        versionName = "0.16.1"
    }
    signingConfigs {
        create("stableDebug") {
            storeFile = rootProject.file(".build/badthefauto-dev.keystore")
            storePassword = "badthefauto-dev-store"
            keyAlias = "badthefauto"
            keyPassword = "badthefauto-key"
        }
    }
    buildTypes {
        getByName("debug") {
            signingConfig = signingConfigs.getByName("stableDebug")
        }
        getByName("release") {
            // Release output is deliberately unsigned until a private production
            // signing key is supplied through GitHub Actions secrets.
            isDebuggable = false
            isMinifyEnabled = true
            isShrinkResources = true
            proguardFiles(getDefaultProguardFile("proguard-android-optimize.txt"))
        }
    }
    compileOptions {
        sourceCompatibility = JavaVersion.VERSION_17
        targetCompatibility = JavaVersion.VERSION_17
    }
    kotlinOptions {
        jvmTarget = "17"
    }
}

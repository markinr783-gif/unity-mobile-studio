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
        versionCode = 19
        versionName = "0.14.1"
    }
    compileOptions {
        sourceCompatibility = JavaVersion.VERSION_17
        targetCompatibility = JavaVersion.VERSION_17
    }
    kotlinOptions {
        jvmTarget = "17"
    }
}

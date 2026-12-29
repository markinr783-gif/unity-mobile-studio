plugins {
    id("com.android.application")
    id("org.jetbrains.kotlin.android")
}
android {
    namespace = "com.markin.blendermobile"
    compileSdk = 35
    defaultConfig {
        applicationId = "com.markin.blendermobile"
        minSdk = 26
        targetSdk = 35
        versionCode = 1
        versionName = "0.1.0"
    }
    compileOptions {
        sourceCompatibility = JavaVersion.VERSION_17
        targetCompatibility = JavaVersion.VERSION_17
    }
    buildTypes {
        getByName("debug") {
            applicationIdSuffix = ".bridge"
            versionNameSuffix = "-bridge"
        }
    }
    kotlinOptions {
        jvmTarget = "17"
    }
}

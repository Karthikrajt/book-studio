plugins {
    id("com.android.application")
    // The Flutter Gradle Plugin must be applied after the Android and Kotlin Gradle plugins.
    id("dev.flutter.flutter-gradle-plugin")
}

android {
    namespace = "in.dhiruvs.kids"
    compileSdk = flutter.compileSdkVersion
    ndkVersion = flutter.ndkVersion

    compileOptions {
        sourceCompatibility = JavaVersion.VERSION_17
        targetCompatibility = JavaVersion.VERSION_17
    }

    defaultConfig {
        // The name in the store for ever once the first version is uploaded (decision D4 in docs/kids-app).
        applicationId = "in.dhiruvs.kids"
        // You can update the following values to match your application needs.
        // For more information, see: https://flutter.dev/to/review-gradle-config.
        minSdk = flutter.minSdkVersion
        targetSdk = flutter.targetSdkVersion
        // Uses the version code from pubspec.yaml. When using split APKs, 1000 * ABI_VERSION
        // is added automatically by Flutter. (https://developer.android.com/studio/build/configure-apk-splits#configure-APK-versions)
        // You can force using the value of versionCode by specifying the `-P force-version-code-ignoring-abi=true`
        // flag during build.
        versionCode = flutter.versionCode
        versionName = flutter.versionName
        // The app's public number at AdMob. Google's own number for trying out, until the owner has an account.
        manifestPlaceholders["adsApp"] = System.getenv("ADMOB_APP_ID")?.ifBlank { null } ?: "ca-app-pub-3940256099942544~3347511713"
    }

    // The owner's upload key comes from GitHub's secrets, only in the build for the store (kids-store.yml).
    val uploadKey = System.getenv("KIDS_UPLOAD_KEY_FILE")?.ifBlank { null }
    if (uploadKey != null) {
        signingConfigs.create("store") {
            storeFile = file(uploadKey)
            storePassword = System.getenv("KIDS_UPLOAD_PASSWORD")
            keyAlias = "upload"
            keyPassword = System.getenv("KIDS_UPLOAD_PASSWORD")
        }
    }

    buildTypes {
        release {
            // Without the upload key the app is for trying out only; the store refuses it.
            signingConfig = signingConfigs.getByName(if (uploadKey != null) "store" else "debug")
        }
    }
}

kotlin {
    compilerOptions {
        jvmTarget = org.jetbrains.kotlin.gradle.dsl.JvmTarget.JVM_17
    }
}

flutter {
    source = "../.."
}

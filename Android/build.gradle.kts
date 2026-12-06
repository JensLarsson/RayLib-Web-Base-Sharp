// The game's Android app: the web build in a web view, run by the engine's GameActivity (Engine/Platform/Android).
// What is the game's own (its name, id, colours, ads) is in game.properties, next to this file.
//
//   gradlew installDebug       builds the app, web build and all, and puts it on the phone or emulator connected
//   gradlew bundleRelease      the app for Google Play -> build/outputs/bundle/release/Game-release.aab
//
// Needs the .NET 10 SDK with the wasm-tools workload (as the web build does), JDK 17 or newer, and the Android SDK
// (ANDROID_HOME, or sdk.dir in local.properties). Android Studio opens this folder as it is.

import java.util.Properties

plugins {
    id("com.android.application") version "9.5.3"
}

val game = Properties().apply { file("game.properties").reader(Charsets.UTF_8).use { load(it) } }

fun setting(name: String): String =
    game.getProperty(name)?.trim()?.takeIf { it.isNotEmpty() } ?: throw GradleException("game.properties has no $name")

// -Pads=true (or false) builds with ads (or without) whatever game.properties says: to try them, or in CI.
val ads = (providers.gradleProperty("ads").orNull ?: setting("ads")).toBoolean()
/** The game's folder, the web build's project: this folder's parent. */
val gameFolder: File = rootDir.parentFile
val engine: File = gameFolder.resolve("Engine/Platform/Android")

// A release build signed with your upload key, from keystore.properties next to this file, which stays out of git:
// storeFile, storePassword, keyAlias, keyPassword. Without it, the release build is left unsigned.
val keystore = file("keystore.properties").takeIf { it.exists() }?.let { f ->
    Properties().apply { f.reader(Charsets.UTF_8).use { load(it) } }
}

android {
    // The engine's code is in engine.app, whatever the game's id; the id is the app's alone.
    namespace = "engine.app"
    compileSdk = 37

    defaultConfig {
        applicationId = setting("id")
        minSdk = 26
        targetSdk = 36
        versionCode = setting("build").toInt()
        versionName = setting("version")

        manifestPlaceholders += mapOf(
            "appName" to setting("name"),
            "orientation" to when (val turn = setting("orientation")) {
                "any" -> "fullUser"
                "portrait" -> "userPortrait"
                "landscape" -> "userLandscape"
                else -> throw GradleException("game.properties: orientation is any, portrait or landscape, not $turn")
            },
            "admobApp" to if (ads) setting("admobApp") else "",
        )
        resValue("color", "game_background", setting("background"))
        resValue("bool", "game_light_bar_icons", (setting("barIcons") == "light").toString())
        resValue("string", "admob_banner", if (ads) setting("admobBanner") else "")
        resValue("string", "admob_rewarded", if (ads) setting("admobRewarded") else "")
    }

    buildFeatures {
        resValues = true
    }

    androidResources {
        // Android leaves out of the assets any folder whose name starts with _ (and files such as .git's), which
        // would leave out the web build's _framework, where .NET is. The same list, without that rule.
        ignoreAssetsPatterns.clear()
        ignoreAssetsPatterns += listOf("!.svn", "!.git", "!.ds_store", "!*.scc", ".*", "!CVS", "!thumbs.db", "!picasa.ini", "!*~")
    }

    signingConfigs {
        if (keystore != null) {
            create("upload") {
                storeFile = file(keystore.getProperty("storeFile"))
                storePassword = keystore.getProperty("storePassword")
                keyAlias = keystore.getProperty("keyAlias")
                keyPassword = keystore.getProperty("keyPassword")
            }
        }
    }

    buildTypes {
        release {
            isMinifyEnabled = true
            isShrinkResources = true
            proguardFiles(getDefaultProguardFile("proguard-android-optimize.txt"))
            signingConfig = signingConfigs.findByName("upload")
        }
    }
}

dependencies {
    implementation("androidx.activity:activity:1.13.0")
    implementation("androidx.core:core:1.19.1")
    implementation("androidx.webkit:webkit:1.18.0")
    if (ads) {
        implementation("com.google.android.gms:play-services-ads:25.5.0")
        implementation("com.google.android.ump:user-messaging-platform:4.0.0")
    }
}

/**
 * The game's web build, made by dotnet publish in the game's folder and copied into the app's assets under web/,
 * where GameActivity serves it from. Gradle runs it again only when a file it is made from has changed.
 */
abstract class WebBuild : DefaultTask() {
    @get:Internal
    abstract val gameDir: DirectoryProperty

    /** What the web build is made from, for Gradle to see when it is out of date. */
    @get:InputFiles
    @get:PathSensitive(PathSensitivity.RELATIVE)
    abstract val sources: ConfigurableFileCollection

    /** -p:SmallDownload=true, as for the build that goes online: a smaller app, but no names in a native crash. */
    @get:Input
    abstract val small: Property<Boolean>

    @get:OutputDirectory
    abstract val output: DirectoryProperty

    @get:Inject
    abstract val exec: ExecOperations

    @get:Inject
    abstract val files: FileSystemOperations

    @TaskAction
    fun build() {
        val dir = gameDir.get().asFile
        exec.exec {
            workingDir = dir
            commandLine("dotnet", "publish", "-r", "browser-wasm", "-c", "Release", "-nologo", "-p:SmallDownload=${small.get()}")
        }
        // bin/Release/<framework>/browser-wasm/AppBundle: the newest, should there be one for another .NET too.
        val bundle = dir.resolve("bin/Release").listFiles().orEmpty()
            .map { it.resolve("browser-wasm/AppBundle") }
            .filter { it.resolve("version.txt").exists() }
            .maxByOrNull { it.resolve("version.txt").lastModified() }
            ?: throw GradleException("dotnet publish made no web build under ${dir.resolve("bin/Release")}")
        files.sync {
            from(bundle)
            into(output.dir("web"))
            exclude(".stamp")
        }
    }
}

androidComponents {
    onVariants { variant ->
        // The engine's Kotlin, with Google's ads or without (game.properties: ads).
        val kotlin = variant.sources.kotlin ?: variant.sources.java!!
        kotlin.addStaticSourceDirectory(engine.resolve("src").path)
        kotlin.addStaticSourceDirectory(engine.resolve(if (ads) "ads" else "noads").path)

        val web = tasks.register<WebBuild>("webBuild" + variant.name.replaceFirstChar { it.uppercase() }) {
            gameDir.set(gameFolder)
            small.set(variant.buildType == "release")
            sources.from(fileTree(gameFolder) {
                include("*.cs", "*.csproj", "global.json", "Scenes/**", "Assets/**", "Web/**", "Engine/**")
                exclude("Engine/Platform/Android/**", "Engine/Platform/iOS/**", "**/bin/**", "**/obj/**")
            })
        }
        variant.sources.assets!!.addGeneratedSourceDirectory(web, WebBuild::output)
    }
}

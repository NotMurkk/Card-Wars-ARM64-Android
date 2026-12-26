"""Rebuild the Android hand panel using Unity's Android JDK and SDK."""
from pathlib import Path
import argparse
import os
import subprocess
import tempfile
import zipfile

def write(archive, name, payload):
    archive.writestr(zipfile.ZipInfo(name),payload,compress_type=zipfile.ZIP_DEFLATED)

def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--android-jar",required=True,type=Path,help="Path to platforms/android-34/android.jar or newer")
    parser.add_argument("--javac",default="javac",help="Path to javac from JDK 11 or newer")
    args=parser.parse_args()
    here=Path(__file__).resolve().parent
    dest=here.parents[1]/'Assets/Plugins/Android/ThorHand.aar'
    dest.parent.mkdir(parents=True,exist_ok=True)
    with tempfile.TemporaryDirectory(dir=here) as directory:
        build=Path(directory)
        classes=build/'classes'
        classes.mkdir()
        subprocess.run([args.javac,'--release','8','-encoding','UTF-8','-cp',args.android_jar,'-d',classes,here/'HandPanel.java'],check=True)
        with zipfile.ZipFile(build/'classes.jar','w') as jar:
            for path in sorted(classes.rglob('*.class')):
                write(jar,path.relative_to(classes).as_posix(),path.read_bytes())
        with zipfile.ZipFile(build/dest.name,'w') as archive:
            write(archive,'classes.jar',(build/'classes.jar').read_bytes())
            write(archive,'res/values/strings.xml','<resources/>')
            write(archive,'AndroidManifest.xml','<manifest xmlns:android="http://schemas.android.com/apk/res/android" package="io.notmurkk.dual"><uses-sdk android:minSdkVersion="26"/></manifest>')
            write(archive,'proguard.txt','-keep class io.notmurkk.dual.HandPanel { public static *; }\n')
        os.replace(build/dest.name,dest)
    print(dest)

if __name__=='__main__':
    main()

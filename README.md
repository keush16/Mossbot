# 모스봇 (MossBot) — Zone 1 프로토타입

Unity 6000.3 + URP 17. 모든 월드/메시/UI/사운드는 런타임 코드로 생성됩니다 (외부 아트 에셋 없음, 폰트만 NanumGothic).

## 빌드 (배치모드)
1. `Unity.exe -batchmode -quit -projectPath . -executeMethod BuildTools.Setup -logFile setup.log`
2. `Unity.exe -batchmode -projectPath . -runTests -testPlatform EditMode -testResults tests.xml -logFile tests.log`
3. `Unity.exe -batchmode -quit -projectPath . -executeMethod BuildTools.BuildWindows -logFile build.log`
4. 스크린샷: `Builds\Win\MossBot.exe -mossshots C:\path\shots`

## 조작
WASD 이동 · Space 점프 · Shift 대시 · 마우스 카메라 · 좌클릭(길게) 멀티툴 · 휠/1·2·3 모드 전환 ·
E 상호작용/카트 · Tab 배낭·제작 · Ctrl+휠 줌 · Esc 일시정지 · F1 조작법 · F11 전체화면

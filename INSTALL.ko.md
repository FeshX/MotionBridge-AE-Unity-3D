[English](INSTALL.md) · [简体中文](INSTALL.zh-CN.md) · [日本語](INSTALL.ja.md) · **한국어**

# MotionBridge · AE → Unity 3D

## 설치와 첫 가져오기

ZIP 전체를 계속 사용할 폴더에 풉니다. 처음에는 AE 프로젝트 복사본과 빈 Unity 씬으로 테스트하세요. Windows에서 After Effects 2024/2025와 Unity 6.3 LTS(6000.3.24f1, uGUI 2.0)로 확인했습니다.

1. **After Effects**　파일 → 스크립트 → 스크립트 파일 실행에서 `ae/FeshX_MotionBridge.jsx` 를 엽니다. 보조 스크립트 4개는 같은 폴더에 둡니다. 패널을 고정하려면 AE 설치 경로의 `Scripts/ScriptUI Panels/` 에 메인 스크립트를 넣고 그 아래 `MotionBridge/` 폴더에 보조 스크립트를 넣습니다. AE를 다시 시작한 뒤 창 메뉴에서 엽니다.
2. **Unity**　Package Manager에서 **+ → Install package from disk…** 를 선택하고 `unity/Packages/com.feshx.motionbridge/package.json` 을 엽니다. 설치 후에도 폴더를 유지하세요. 컴파일이 끝나면 **Tools → FeshX MotionBridge → Open Window · 打开窗口** 를 선택합니다.
3. **표시 언어**　두 패널은 **Auto / 自动**, **简体中文**, **English** 중 선택한 설정을 각각 저장합니다. 자동 모드에서는 AE 스크립트 환경이나 Unity가 감지한 시스템 언어가 중국어이면 중국어 간체로, 그 외에는 영어로 표시합니다. Unity 메뉴는 영어와 중국어를 함께 표시합니다. 새 언어로 보고서를 만들려면 다시 가져오세요.

## 3D 모션 재생하기 · 실험 기능

1. AE에서 작업 영역을 짧게 설정합니다. 정사각형 픽셀을 사용하고 3D 레이어 하나와 전체 구간에서 활성화된 원근 카메라 한 대로 시작하세요. 카메라가 전환되면 구간별로 내보냅니다.
2. 패널에서 컴포지션을 새로 고치고 레이어 범위와 쓰기 가능한 기존 폴더를 선택합니다. **Sample work area motion (experimental)** 을 누릅니다.
3. 완성된 `Motion-*.json` 을 Unity의 `Assets` 에 복사합니다. Project 창에서 **01** 의 **Motion JSON** 필드로 드래그한 뒤 **Create motion hierarchy** 를 누릅니다.
4. 각 레이어의 RectTransform에 RawImage를 추가하고 원본 크기에 맞는 텍스처를 연결합니다. 가져온 카메라의 컬링 마스크와 출력 대상을 설정한 뒤 활성화합니다. 다른 카메라가 화면을 덮지 않는지 확인하세요.
5. 플레이 모드로 전환합니다. `MotionBridgeSamplePlayer` 는 작업 영역의 첫 프레임을 0으로 셉니다. `Seek(0)` 으로 첫 프레임을 확인하고 `Play(0)` 으로 처음부터 재생할 수 있습니다.

JSON에는 프레임별로 계산된 트랜스폼, 불투명도, 카메라 값이 담깁니다. 원본 이미지, 중첩 컴포지션 연결, 효과는 따로 설정합니다. 복잡한 효과는 필요한 부분만 AE에서 미리 렌더링할 수 있습니다. 원본 표현식과 편집 가능한 이징 곡선은 AE에 남습니다.

## 한 프레임을 클릭할 수 있는 메뉴로 만들기

1. 클래식 3D 컴포지션에서 전환할 프레임으로 이동합니다. 정사각형 픽셀을 사용하고 작업 색상 공간은 없음으로 설정합니다. 활성 카메라 한 대를 사용하고 피사계 심도를 끕니다. 버튼으로 만들 바깥쪽 3D 프리컴프를 선택하고 변형 축소(Collapse Transformations)를 끕니다. 바깥 레이어는 일반 혼합 모드로 설정하고 마스크, 트랙 매트, 효과는 사용하지 않습니다.
2. **Export layered handoff · Selected precomps as buttons** 를 누릅니다. Unity의 **02** 에서 `manifest.json` 이 들어 있는 폴더를 선택하고 **Import** 를 누릅니다.
3. 생성된 프리팹을 씬에 배치하고 카메라, EventSystem, 클릭 영역을 확인합니다. 각 Button의 **On Click** 에 동작을 연결합니다.
4. 메뉴를 미리 불러오고 플레이어의 `Completed` 이벤트가 발생하거나 영상이 끝나면 표시합니다. 호버 효과, 효과음, 이동할 씬은 Unity에서 설정합니다.

## 문제 해결

- **출력 파일이 없음**　활성 컴포지션과 AE 스크립트의 파일 쓰기 권한, 폴더 권한을 확인하세요. 미완성 `.partial` 파일은 사용하지 마세요.
- **Game 뷰가 비어 있음**　텍스처 연결과 카메라 활성화 상태를 확인하세요. 이미지가 포함된 메뉴는 위의 메뉴 내보내기 절차를 따르세요.
- **위치가 어긋남**　프레임 번호, 화면 비율, 카메라를 확인하세요. 가져오기 보고서는 Unity 프로젝트의 `Logs/MotionBridge/` 에 있습니다.

[프로젝트](https://github.com/FeshX/MotionBridge-AE-Unity-3D) · [문제 신고](https://github.com/FeshX/MotionBridge-AE-Unity-3D/issues)

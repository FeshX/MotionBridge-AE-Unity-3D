[English](README.md) · [简体中文](README.zh-CN.md) · [日本語](README.ja.md) · **한국어**

# MotionBridge · AE → Unity 3D

**After Effects의 3D 레이어와 카메라 움직임을 Unity에서 재생하고, 등장 애니메이션이 끝나면 바로 조작할 수 있는 메뉴로 전환합니다.**

**[두 플러그인 다운로드 v0.2.0](https://github.com/FeshX/MotionBridge-AE-Unity-3D/releases/download/v0.2.0/MotionBridge-AE-Unity-3D-v0.2.0.zip)** · [설치와 첫 가져오기](INSTALL.ko.md) · [Unity UPM](unity/Packages/com.feshx.motionbridge/) · [AE JSX](ae/)

| AE와 Unity의 동일 프레임 비교 | Unity 버튼 조작 |
| :---: | :---: |
| ![움직이는 구분선 왼쪽은 AE 원본, 오른쪽은 Unity 렌더링 결과](docs/media/wipe.gif) | ![두 버튼을 눌러 각각 다른 씬으로 이동한 뒤 메뉴로 돌아오는 모습](docs/media/click.gif) |

## 목적에 따라 선택하는 두 가지 방법

| 목표 | After Effects | Unity |
| --- | --- | --- |
| **3D 모션 재생하기(실험 기능)** | 작업 영역에서 레이어 트랜스폼, 기준점, 불투명도, 카메라 줌을 프레임별로 기록합니다. | 모션 JSON을 가져와 텍스처를 연결하고 카메라를 활성화합니다. `MotionBridgeSamplePlayer` 로 재생하거나 특정 프레임으로 이동합니다. |
| **한 프레임을 메뉴로 만들기** | 원하는 프레임에서 버튼으로 쓸 3D 프리컴프를 선택하고 배경과 버튼을 분리해 내보냅니다. | `manifest.json` 이 들어 있는 폴더를 가져와 uGUI 프리팹을 생성하고 각 버튼에 클릭 이벤트를 연결합니다. |

두 방법은 각각 사용할 수 있습니다. 메뉴를 미리 불러온 뒤 애니메이션이 끝날 때 전환해도 됩니다. 인트로 영상이 이미 있다면 메뉴만 내보내면 됩니다. 모션 JSON은 프레임별 계산 결과를 저장합니다. 이미지, 중첩 컴포지션, 효과는 별도로 설정합니다. 원본 이징 곡선과 표현식 코드는 AE에 남습니다. 구간마다 원근 카메라 한 대를 사용하고 카메라가 전환되는 지점에서 나누어 내보내세요.

## 패널 언어

두 패널의 기본값은 **Auto / 自动** 입니다. AE는 스크립트 환경 언어를, Unity는 시스템 언어를 확인합니다. 중국어 환경에서는 중국어 간체로, 그 외에는 영어로 표시합니다. **English** 또는 **简体中文** 을 직접 선택하면 각 앱이 설정을 따로 저장합니다. 레이어 이름과 이미지 속 문구는 원본 그대로 유지합니다.

<details>
<summary>영어 및 중국어 간체 패널 보기</summary>

| After Effects | Unity |
| :---: | :---: |
| ![MotionBridge AE (en)](docs/media/ae-panel-en.jpg) | ![MotionBridge Unity (en)](docs/media/unity-panel-en.jpg) |
| [AE · 简体中文](docs/media/ae-panel-zh.jpg) | [Unity · 简体中文](docs/media/unity-panel-zh.jpg) |

</details>

## 사용 예시 · AE의 두 뷰에서 Unity 씬까지

개인 게임 프로젝트 《代神行窃》의 예시입니다. 다운로드에는 AE 내보내기 패널, Unity 에디터 및 런타임 패키지, 설치 안내서가 들어 있습니다. 게임 프로젝트와 아트 리소스는 별도입니다.

**After Effects**　왼쪽 사용자 정의 뷰에는 레이어 간 공간 관계가 보이고 오른쪽 활성 카메라에는 합성 결과가 보입니다.

![After Effects · 왼쪽 사용자 정의 뷰에는 레이어 간 공간 관계가 보이고 오른쪽 활성 카메라에는 합성 결과가 보입니다.](docs/media/after-effects.png)

**Unity**　왼쪽 위 Scene 뷰에서는 캐릭터와 UI 평면 사이의 거리가 잘 보이도록 배경을 숨겼습니다. 왼쪽 아래 Game 뷰에는 카메라 출력이 보입니다. 오른쪽 계층 구조를 펼치면 편성, 임무 등의 버튼을 개별적으로 선택할 수 있습니다.

[![Unity · Scene / Game / Hierarchy / Inspector](docs/media/unity-editor.jpg)](docs/media/unity-editor.jpg)

[Unity 원본 이미지](docs/media/unity-game.png) · [나란히 비교한 영상](comparisons/score-menu/Compare.mp4) · [프레임별 데이터와 오프라인 비교 도구](comparisons/score-menu/)

### 이 장면의 재현 정확도

749–1199 프레임 구간을 1920 × 1080, 60 fps로 검증했습니다. GIF는 일부만 보여 주며 측정에는 **PNG 원본 451쌍 전체** 를 사용했습니다.

| 측정 항목 | 평균 | P99 |
| --- | ---: | ---: |
| [3D 평면 15개에서 측정한 모서리 27,060개의 투영 위치 오차](comparisons/score-menu/geometry.json) | 0.000318 px | 0.000610 px |
| [RGB 채널별 절대 차이](comparisons/score-menu/pixels.json) | 0.466 / 255 | 8 / 255 |

모서리 오차는 위치만 평가합니다. 이 예시에서는 AE에서 내보낸 마스크, 텍스트, 부분 와이프용 텍스처를 추가로 사용했습니다. 렌즈 흐림과 변위 효과는 Unity에서 근사했습니다. 수치는 이 장면에만 해당합니다.

---

Windows에서 After Effects 2024/2025와 Unity 6.3 LTS로 테스트했습니다. Unity 패키지 ID는 `com.feshx.motionbridge` 입니다.

[개발 문서(중국어)](docs/development.md) · [샘플 데이터](fixtures/) · [문제 신고](https://github.com/FeshX/MotionBridge-AE-Unity-3D/issues)

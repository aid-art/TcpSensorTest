# FPGateway TCP Sensor Test App

FPP11-1 설비에서 기존 COM4 Serial to USB 대신 USR-W610 RS232 to Ethernet 컨버터를 통해 센서보드 프레임을 TCP로 수신하는지 검증하기 위한 별도 테스트앱입니다.

## 수신 프레임

- 형식: `값1,값2,값3,값4#`
- 예: `95,27,642,0#`
- 값1: 전류 Raw
- 값2: 전압 Raw
- 값3: 가스유량 Raw
- 값4: 무시
- 종료 문자: `#`

## 사용 방법

1. USR-W610을 TCP Server 모드로 설정하고 IP/Port를 확인합니다.
2. 앱에서 IP와 Port를 입력합니다. 기본 Port는 `8899`입니다.
3. `Connect` 버튼을 누릅니다.
4. 용접 아크 ON/OFF 중 Raw 로그와 Parse Error 로그를 확인합니다.
5. 연결이 끊기는 환경이면 `Auto Reconnect`를 체크해 재연결 동작을 확인합니다.


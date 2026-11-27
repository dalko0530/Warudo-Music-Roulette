내장 `Send Message To Screen Browser`는 `window.WARUDO_API.onEvent`에 `message` 이벤트를 전달한다. 실제 로그와 실행으로 확인했다. API 객체가 로드 후 교체될 수 있어 브리지 페이지가 대상 변경을 감시한다. Vuplex 기본 메시지 수신 방식과 다르다.

실제 노드 포트:
- SOOP 1.1.0 `On SOOP Balloon Gift`: UserId, UserNickname, Count.
- 설치된 치지직 후원 수신: DonatorChannelId, DonatorNickname, PayAmount.
- String Length → Convert To String → String Concatenation → Send Message To Screen Browser로 메시지를 만든다.

String Concatenation은 Input Count 7로 설정한다. 연결은 다음과 같다.

| 입력 | SOOP | 치지직 |
|---|---|---|
| Input1 | 문자열 `DR1\|soop\|` | 문자열 `DR1\|chzzk\|` |
| Input2 | Count → Convert To String.Result | PayAmount → Convert To String.Result |
| Input3 | 문자열 `\|` | 문자열 `\|` |
| Input4 | UserId → String Length → Convert To String.Result | DonatorChannelId → String Length → Convert To String.Result |
| Input5 | 문자열 `\|` | 문자열 `\|` |
| Input6 | UserId | DonatorChannelId |
| Input7 | UserNickname | DonatorNickname |

Concat.Result를 Send Message To Screen Browser.Message에, 후원 노드 Exit를 해당 노드 Enter에 연결한다. Screen 입력은 별도 수신 브리지를 선택한다. 두 플랫폼의 흐름은 분리한다. 로그인과 채널 연결·재연결은 설치된 플랫폼 플러그인의 설정에서 관리한다.

메시지 형식은 `DR1|플랫폼|수량|후원자ID의 UTF-16 길이|후원자ID닉네임`이다. 문자열은 스크립트로 실행하지 않으며 닉네임에 구분자·따옴표·HTML이 있어도 길이로 구분한다. 테스트는 `DRT1` 접두사를 사용한다.

브라우저 IndexedDB에 수신별 무작위 ID와 메시지를 저장한 후 서버로 보낸다. 서버 저장 응답을 받아야 브라우저 보관함에서 제거한다. 같은 보관 항목의 재전달은 중복 저장하지 않는다. 원래 플랫폼 ID가 없으므로 플랫폼이 재연결 때 다시 보낸 같은 후원을 다른 후원과 완전히 구분할 수는 없다. 닉네임·금액으로 합치지 않는다. 프로그램·브라우저에 도달하기 전 누락을 복원한다고 표시하지 않는다.


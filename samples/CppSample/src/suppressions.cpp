// rules: RKCPP011 RKCPP019
#include <fake_std.h>

// @RKCPP019
int First(); // NOLINT(RKCPP011)
int Second(); // NOLINT(RKCPP011): 외부 API가 int를 돌려준다
// @RKCPP019
// NOLINTNEXTLINE(RKCPP011)
int Third();
// NOLINTNEXTLINE(RKCPP011): 외부 API가 int를 돌려준다
int Fourth();
// NOLINTBEGIN(RKCPP011): 외부 헤더의 선언을 옮겨 왔다
int Fifth();
// NOLINTEND(RKCPP011)
// @RKCPP019
int Sixth(); // NOLINT
// @RKCPP011
int Seventh(); // NOLINT(cppcoreguidelines-avoid-magic-numbers)

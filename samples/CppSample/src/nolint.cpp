// rules: RKCPP011
#include <fake_std.h>

int Count(); // NOLINT(RKCPP011)
// NOLINTNEXTLINE(RKCPP*)
int Other();
// NOLINTBEGIN(RKCPP011)
int Third();
// NOLINTEND(RKCPP011)
// @RKCPP011
int Fourth(); // NOLINT(RKCPP002)

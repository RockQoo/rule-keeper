// rules: RKCPP002
#include <fake_std.h>

namespace Game
{
    bool TryOpen(bool& opened);
    // @RKCPP002
    bool IsOpen(bool& opened);
    // @RKCPP002
    bool TryClose(bool closed);
    // @RKCPP002
    bool TryLock(const bool& locked);
}

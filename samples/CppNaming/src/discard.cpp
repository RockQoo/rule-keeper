// rules: RKCPP003
#include <fake_std.h>

namespace Game
{
    void Ignore(std::vector<int32_t>& _)
    {
    }

    // @RKCPP003
    void Keep(std::vector<int32_t>& _value);
}

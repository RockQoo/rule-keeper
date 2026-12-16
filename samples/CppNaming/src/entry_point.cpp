// rules: RKCPP003
#include <fake_std.h>

int main(int argc, char* argv[])
{
    return argc > 0 && argv != nullptr ? 0 : 1;
}

namespace Game
{
    // @RKCPP003
    void Start(int32_t count, std::vector<int32_t> argv);
}

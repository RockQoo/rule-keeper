// rules: RKCPP002
#include <fake_std.h>

namespace Game
{
    bool ReadBool(const uint8_t* bytes);
    void WriteBool(bool value);
    bool OptBool(const char* key, bool fallback);
    bool ToBoolean(int32_t number);
    // @RKCPP002
    bool ReadFlag(const uint8_t* bytes);
    // @RKCPP002
    bool CheckBool(
        // @RKCPP002
        bool value);
    // @RKCPP002
    bool Readable();
}

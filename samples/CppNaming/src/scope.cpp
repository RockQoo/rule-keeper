// rules: RKCPP003
#include "scope.h"

namespace Game
{
    int32_t Split::Read(int32_t key)
    {
        return _entry[key] + _shared[key] + table[key];
    }

    void Load(std::map<int32_t, int32_t>& entry)
    {
        entry[1] = 2;
    }
}

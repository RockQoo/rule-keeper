// rules: RKCPP003
#pragma once
#include <fake_std.h>

namespace Game
{
    // @RKCPP003
    extern std::map<int32_t, int32_t> g_table;

    // @RKCPP003
    void Load(std::map<int32_t, int32_t>& entry);

    class Split
    {
    public:
        int32_t Read(int32_t key);
        // @RKCPP003
        std::map<int32_t, int32_t> table;

    protected:
        // @RKCPP003
        std::map<int32_t, int32_t> _shared;

    private:
        // @RKCPP003
        std::map<int32_t, int32_t> _entry;
    };

    class Befriended
    {
    public:
        int32_t Read(int32_t key) { return _entry[key]; }

    private:
        friend class Split;
        // @RKCPP003
        std::map<int32_t, int32_t> _entry;
    };

    class Whole
    {
    public:
        int32_t Read(int32_t key) { return _entry[key]; }
        int32_t ReadOut(int32_t key);

    private:
        std::map<int32_t, int32_t> _entry;
    };

    inline int32_t Whole::ReadOut(int32_t key)
    {
        return _entry.at(key);
    }
}

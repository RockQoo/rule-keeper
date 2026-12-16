// rules: RKCPP003
#include <fake_std.h>

namespace Game
{
    size_t Many(int32_t key)
    {
        size_t total = 0;
        // @RKCPP003
        std::map<int32_t, int32_t> looped;
        for (auto& pair : looped)
        {
            total += pair.second;
        }

        // @RKCPP003
        std::map<int32_t, int32_t> sized;
        total += sized.size() + sized[key];
        // @RKCPP003
        std::map<int32_t, int32_t> checked;
        total += checked.empty() ? 0 : checked[key];
        // @RKCPP003
        std::unordered_map<int32_t, int32_t> added;
        added.emplace(key, 1);
        // @RKCPP003
        std::unordered_map<int32_t, int32_t> tried;
        tried.try_emplace(key, 1);
        // @RKCPP003
        std::map<int32_t, int32_t> inserted;
        inserted.insert({key, 1});
        // @RKCPP003
        std::map<int32_t, int32_t> removed;
        total += removed.erase(key);
        // @RKCPP003
        std::map<int32_t, int32_t> cleared;
        cleared.clear();
        // @RKCPP003
        std::map<int32_t, int32_t> walked;
        total += walked.begin()->second;
        // @RKCPP003
        std::map<int32_t, int32_t> reversed;
        total += reversed.rbegin()->second;
        // @RKCPP003
        std::map<int32_t, int32_t> bounded;
        total += bounded.lower_bound(key)->second;
        // @RKCPP003
        std::map<int32_t, int32_t> counted;
        total += std::ranges::count(counted) + counted[key];
        // @RKCPP003
        std::map<int32_t, int32_t> measured;
        total += std::size(measured) + measured[key];
        // @RKCPP003
        std::map<int32_t, int32_t> filtered;
        total += std::erase_if(filtered, [](const auto&) { return true; });
        // @RKCPP003
        std::map<int32_t, int32_t> extracted;
        total += extracted.extract(key).second;
        // @RKCPP003
        std::map<int32_t, int32_t> merged;
        merged.merge(looped);
        std::map<int32_t, int32_t> entry;
        entry[key] = 1;
        return total + entry[key];
    }
}

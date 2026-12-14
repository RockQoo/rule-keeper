// 시험용 표준 라이브러리 흉내. 실제 표준 헤더 없이 검사기를 돌리려고 쓴다(시스템 include 폴더로 넘긴다).
#pragma once

using int8_t = signed char;
using int16_t = short;
using int32_t = int;
using int64_t = long long;
using uint8_t = unsigned char;
using uint32_t = unsigned int;
using uint64_t = unsigned long long;
using size_t = decltype(sizeof(0));

namespace std
{
    using ::int32_t;
    using ::size_t;

    template <class T>
    class vector
    {
    public:
        bool empty() const { return true; }
    };

    template <class T>
    class shared_ptr
    {
    };

    template <class T>
    class weak_ptr
    {
    };

    template <class T>
    class unique_ptr
    {
    };

    template <class T>
    struct atomic
    {
    };

    class string
    {
    };
}

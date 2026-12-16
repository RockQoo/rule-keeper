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

    template <class E>
    class initializer_list
    {
    public:
        constexpr initializer_list() noexcept : _first(nullptr), _last(nullptr) {}

    private:
        const E* _first;
        const E* _last;
    };

    template <class T>
    T&& move(T& value) noexcept;

    template <class T>
    const T& as_const(T& value) noexcept;

    template <class T>
    void swap(T& left, T& right) noexcept;

    template <class C>
    size_t size(const C& container);

    template <class C, class P>
    size_t erase_if(C& container, P predicate)
    {
        return 0;
    }

    template <class T>
    class vector
    {
    public:
        bool empty() const { return true; }
        T& operator[](size_t index);
        size_t size() const;
    };

    template <class T, size_t N>
    class array
    {
    public:
        T& operator[](size_t index);
    };

    template <class K, class V>
    struct pair
    {
        K first;
        V second;
    };

    // 사전형 컨테이너의 공통 멤버. 실제 표준 라이브러리처럼 멤버 일부는 부모 클래스에 둔다.
    template <class K, class V>
    class _Keyed
    {
    public:
        using value_type = pair<const K, V>;
        using iterator = value_type*;

        V& at(const K& key);
        iterator find(const K& key);
        bool contains(const K& key) const;
        size_t count(const K& key) const;
        iterator begin();
        iterator end();
        iterator rbegin();
        iterator lower_bound(const K& key);
        size_t size() const;
        bool empty() const;
        void clear();
        void insert(const value_type& value);
        template <class... A>
        void emplace(A&&... values);
        template <class... A>
        void try_emplace(const K& key, A&&... values);
        void insert_or_assign(const K& key, const V& value);
        size_t erase(const K& key);
        value_type extract(const K& key);
        void merge(_Keyed& other);
        void reserve(size_t count);
        void swap(_Keyed& other) noexcept;
    };

    template <class K, class V>
    class map : public _Keyed<K, V>
    {
    public:
        map() = default;
        map(initializer_list<pair<const K, V>> values);
        V& operator[](const K& key);
    };

    template <class K, class V>
    class unordered_map : public _Keyed<K, V>
    {
    public:
        V& operator[](const K& key);
    };

    template <class K, class V>
    class multimap : public _Keyed<K, V>
    {
    };

    template <class K>
    class set : public _Keyed<K, K>
    {
    };

    namespace pmr
    {
        template <class K, class V>
        using map = std::map<K, V>;
    }

    namespace ranges
    {
        struct _Count_fn
        {
            template <class R>
            size_t operator()(R& range) const;
        };

        inline constexpr _Count_fn count{};
    }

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

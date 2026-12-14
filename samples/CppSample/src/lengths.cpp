// rules: RKCPP006 RKCPP007
#include <fake_std.h>

void Short()
{
}

// @RKCPP006
void Longer()
{
    int32_t first = 0;
    (void)first;
}

struct Small
{
    int32_t value = 0;
};

// @RKCPP007
struct Large
{
    int32_t first = 0;
    int32_t second = 0;
    int32_t third = 0;
};

// @RKCPP006
void Longest()
{
    int32_t first = 0;
    int32_t second = 0;
    int32_t third = 0;
    (void)first;
    (void)second;
    (void)third;
}

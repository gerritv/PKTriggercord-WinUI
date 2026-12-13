#include <stddef.h>
#include <string.h>
#include "js0n.h"

typedef struct {
    const char *begin;
    size_t length;
} js0n_range;

static void skip_space(const char **cursor, const char *end)
{
    while (*cursor < end && (**cursor == ' ' || **cursor == '\t' ||
                              **cursor == '\r' || **cursor == '\n')) {
        ++*cursor;
    }
}

/* Returns the string contents without the surrounding quotes. */
static int read_string(const char **cursor, const char *end, js0n_range *range)
{
    const char *start;
    if (*cursor >= end || **cursor != '"') {
        return 0;
    }

    start = ++*cursor;
    while (*cursor < end) {
        if (**cursor == '\\') {
            ++*cursor;
            if (*cursor >= end) {
                return 0;
            }
            ++*cursor;
        } else if (**cursor == '"') {
            range->begin = start;
            range->length = (size_t)(*cursor - start);
            ++*cursor;
            return 1;
        } else {
            ++*cursor;
        }
    }
    return 0;
}

/* Returns one JSON value; compound values include their delimiters. */
static int read_value(const char **cursor, const char *end, js0n_range *range)
{
    const char *start;
    char open;
    size_t depth = 0;
    int in_string = 0;

    skip_space(cursor, end);
    if (*cursor >= end) {
        return 0;
    }

    if (**cursor == '"') {
        return read_string(cursor, end, range);
    }

    start = *cursor;
    open = **cursor;
    if (open == '{' || open == '[') {
        while (*cursor < end) {
            char ch = **cursor;
            if (in_string) {
                if (ch == '\\') {
                    ++*cursor;
                    if (*cursor >= end) {
                        return 0;
                    }
                } else if (ch == '"') {
                    in_string = 0;
                }
            } else if (ch == '"') {
                in_string = 1;
            } else if (ch == '{' || ch == '[') {
                ++depth;
            } else if (ch == '}' || ch == ']') {
                if (depth == 0) {
                    return 0;
                }
                --depth;
                ++*cursor;
                if (depth == 0) {
                    range->begin = start;
                    range->length = (size_t)(*cursor - start);
                    return 1;
                }
                continue;
            }
            ++*cursor;
        }
        return 0;
    }

    while (*cursor < end && **cursor != ',' && **cursor != '}' &&
           **cursor != ']' && **cursor != ' ' && **cursor != '\t' &&
           **cursor != '\r' && **cursor != '\n') {
        ++*cursor;
    }
    if (*cursor == start) {
        return 0;
    }
    range->begin = start;
    range->length = (size_t)(*cursor - start);
    return 1;
}

static const char *find_key(const char *key, size_t key_length,
                            const char *json, size_t json_length,
                            size_t *value_length)
{
    const char *cursor = json;
    const char *end = json + json_length;
    js0n_range name, value;

    skip_space(&cursor, end);
    if (cursor >= end || *cursor != '{') {
        return NULL;
    }
    ++cursor;

    while (cursor < end) {
        skip_space(&cursor, end);
        if (cursor >= end || *cursor == '}') {
            return NULL;
        }
        if (!read_string(&cursor, end, &name)) {
            return NULL;
        }

        skip_space(&cursor, end);
        if (cursor >= end || *cursor != ':') {
            return NULL;
        }
        ++cursor;
        if (!read_value(&cursor, end, &value)) {
            return NULL;
        }

        if (name.length == key_length &&
            memcmp(name.begin, key, key_length) == 0) {
            *value_length = value.length;
            return value.begin;
        }

        skip_space(&cursor, end);
        if (cursor < end && *cursor == ',') {
            ++cursor;
        } else if (cursor < end && *cursor == '}') {
            return NULL;
        } else {
            return NULL;
        }
    }
    return NULL;
}

static const char *array_item(size_t wanted, const char *json,
                              size_t json_length, size_t *value_length)
{
    const char *cursor = json;
    const char *end = json + json_length;
    js0n_range value;
    size_t index = 0;

    skip_space(&cursor, end);
    if (cursor >= end || *cursor != '[') {
        return NULL;
    }
    ++cursor;

    while (cursor < end) {
        skip_space(&cursor, end);
        if (cursor >= end || *cursor == ']') {
            return NULL;
        }
        if (!read_value(&cursor, end, &value)) {
            return NULL;
        }
        if (index == wanted) {
            *value_length = value.length;
            return value.begin;
        }
        ++index;

        skip_space(&cursor, end);
        if (cursor < end && *cursor == ',') {
            ++cursor;
        } else if (cursor < end && *cursor == ']') {
            return NULL;
        } else {
            return NULL;
        }
    }
    return NULL;
}

const char *js0n(const char *key, size_t key_length,
                 const char *json, size_t json_length, size_t *value_length)
{
    if (value_length != NULL) {
        *value_length = 0;
    }
    if (json == NULL || json_length == 0 || value_length == NULL) {
        return NULL;
    }
    if (key == NULL) {
        return array_item(key_length, json, json_length, value_length);
    }
    if (key_length == 0) {
        key_length = strlen(key);
    }
    return find_key(key, key_length, json, json_length, value_length);
}

#include <stddef.h>
#include <stdio.h>
#include "pslr.h"
#include <stdlib.h>
#include <string.h>
#include "js0n.h"

_Static_assert(sizeof(void *) == 8, "The native ABI probe must target x64.");
_Static_assert(sizeof(pslr_rational_t) == 8, "Unexpected pslr_rational_t layout.");
_Static_assert(sizeof(pslr_status) == 256, "Unexpected pslr_status layout.");
_Static_assert(offsetof(pslr_status, current_iso) == 4, "Unexpected pslr_status field offset.");
_Static_assert(offsetof(pslr_status, current_shutter_speed) == 8, "Unexpected pslr_status field offset.");
_Static_assert(sizeof(pslr_bool_setting) == 8, "Unexpected pslr_bool_setting layout.");
_Static_assert(offsetof(pslr_bool_setting, value) == 4, "Unexpected pslr_bool_setting field offset.");
_Static_assert(sizeof(pslr_uint16_setting) == 8, "Unexpected pslr_uint16_setting layout.");
_Static_assert(offsetof(pslr_uint16_setting, value) == 4, "Unexpected pslr_uint16_setting field offset.");
_Static_assert(sizeof(pslr_settings) == 80, "Unexpected pslr_settings layout.");
_Static_assert(sizeof(pslr_buffer_type) == 4, "Unexpected enum width.");
_Static_assert(sizeof(pslr_result) == 4, "Unexpected enum width.");

static int verify_settings_json(void)
{
    FILE *file = fopen("pentax_settings.json", "rb");
    long file_length;
    char *json;
    size_t model_length, fields_length, item_length, name_length;
    const char *model, *fields, *first_item, *name;

    if (file == NULL || fseek(file, 0, SEEK_END) != 0) {
        if (file != NULL) fclose(file);
        return 0;
    }
    file_length = ftell(file);
    if (file_length <= 0 || fseek(file, 0, SEEK_SET) != 0) {
        fclose(file);
        return 0;
    }
    json = (char *)malloc((size_t)file_length);
    if (json == NULL || fread(json, 1, (size_t)file_length, file) != (size_t)file_length) {
        free(json);
        fclose(file);
        return 0;
    }
    fclose(file);

    model = js0n("0x13222", 7, json, (size_t)file_length, &model_length);
    fields = model ? js0n("fields", 6, model, model_length, &fields_length) : NULL;
    first_item = fields ? js0n(NULL, 0, fields, fields_length, &item_length) : NULL;
    name = first_item ? js0n("name", 4, first_item, item_length, &name_length) : NULL;
    if (name == NULL || name_length != strlen("bulb_mode_press_press") ||
        memcmp(name, "bulb_mode_press_press", name_length) != 0) {
        free(json);
        return 0;
    }
    free(json);
    return 1;
}

int main(void)
{
    if (!verify_settings_json()) {
        fprintf(stderr, "js0n compatibility check failed for Pentax settings data.\n");
        return 1;
    }
    printf("json_parser=ok (0x13222 fields[0])\n");
    printf("pointer=%zu\n", sizeof(void *));
    printf("pslr_rational_t=%zu\n", sizeof(pslr_rational_t));
    printf("pslr_status=%zu\n", sizeof(pslr_status));
    printf("pslr_status.current_iso=%zu\n", offsetof(pslr_status, current_iso));
    printf("pslr_status.current_shutter_speed=%zu\n", offsetof(pslr_status, current_shutter_speed));
    printf("pslr_bool_setting=%zu\n", sizeof(pslr_bool_setting));
    printf("pslr_uint16_setting=%zu\n", sizeof(pslr_uint16_setting));
    printf("pslr_settings=%zu\n", sizeof(pslr_settings));
    printf("pslr_buffer_type=%zu\n", sizeof(pslr_buffer_type));
    printf("pslr_result=%zu\n", sizeof(pslr_result));
    return 0;
}

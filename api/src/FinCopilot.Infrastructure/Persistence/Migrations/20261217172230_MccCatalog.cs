using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace FinCopilot.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class MccCatalog : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                table: "mcc_categories",
                columns: new[] { "mcc", "category_id", "is_preauth", "is_precise", "source" },
                values: new object[,]
                {
                    { "3000", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3001", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3002", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3003", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3004", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3005", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3006", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3007", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3008", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3009", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3010", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3011", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3012", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3013", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3014", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3015", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3016", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3017", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3018", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3019", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3020", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3021", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3022", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3023", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3024", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3025", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3026", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3027", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3028", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3029", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3030", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3031", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3032", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3033", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3034", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3035", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3036", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3037", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3038", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3039", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3040", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3041", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3042", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3043", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3044", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3045", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3046", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3047", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3048", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3049", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3050", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3051", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3052", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3053", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3054", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3055", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3056", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3057", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3058", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3059", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3060", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3061", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3062", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3063", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3064", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3065", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3066", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3067", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3068", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3069", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3070", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3071", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3072", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3073", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3074", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3075", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3076", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3077", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3078", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3079", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3080", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3081", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3082", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3083", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3084", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3085", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3086", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3087", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3088", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3089", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3090", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3091", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3092", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3093", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3094", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3095", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3096", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3097", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3098", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3099", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3100", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3101", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3102", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3103", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3104", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3105", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3106", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3107", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3108", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3109", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3110", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3111", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3112", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3113", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3114", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3115", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3116", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3117", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3118", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3119", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3120", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3121", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3122", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3123", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3124", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3125", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3126", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3127", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3128", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3129", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3130", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3131", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3132", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3133", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3134", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3135", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3136", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3137", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3138", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3139", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3140", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3141", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3142", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3143", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3144", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3145", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3146", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3147", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3148", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3149", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3150", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3151", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3152", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3153", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3154", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3155", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3156", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3157", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3158", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3159", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3160", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3161", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3162", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3163", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3164", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3165", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3166", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3167", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3168", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3169", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3170", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3171", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3172", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3173", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3174", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3175", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3176", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3177", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3178", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3179", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3180", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3181", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3182", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3183", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3184", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3185", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3186", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3187", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3188", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3189", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3190", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3191", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3192", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3193", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3194", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3195", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3196", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3197", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3198", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3199", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3200", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3201", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3202", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3203", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3204", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3205", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3206", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3207", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3208", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3209", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3210", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3211", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3212", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3213", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3214", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3215", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3216", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3217", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3218", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3219", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3220", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3221", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3222", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3223", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3224", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3225", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3226", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3227", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3228", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3229", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3230", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3231", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3232", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3233", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3234", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3235", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3236", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3237", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3238", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3239", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3240", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3241", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3242", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3243", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3244", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3245", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3246", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3247", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3248", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3249", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3250", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3251", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3252", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3253", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3254", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3255", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3256", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3257", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3258", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3259", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3260", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3261", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3262", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3263", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3264", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3265", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3266", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3267", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3268", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3269", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3270", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3271", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3272", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3273", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3274", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3275", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3276", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3277", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3278", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3279", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3280", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3281", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3282", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3283", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3284", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3285", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3286", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3287", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3288", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3289", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3290", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3291", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3292", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3293", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3294", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3295", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3296", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3297", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3298", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "3299", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "4111", 4, false, true, "Visa MDSM / ISO 18245" },
                    { "4112", 4, false, true, "Visa MDSM / ISO 18245" },
                    { "4121", 4, false, true, "Visa MDSM / ISO 18245" },
                    { "4131", 4, false, true, "Visa MDSM / ISO 18245" },
                    { "4411", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "4511", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "4582", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "4722", 10, false, true, "Visa MDSM / ISO 18245" },
                    { "4784", 4, false, true, "Visa MDSM / ISO 18245" },
                    { "4789", 4, false, false, "Visa MDSM / ISO 18245" },
                    { "4812", 6, false, false, "Visa MDSM / ISO 18245" },
                    { "4814", 25, false, true, "Visa MDSM / ISO 18245" },
                    { "4829", 20, false, false, "Visa MDSM / ISO 18245" },
                    { "4899", 11, false, true, "Visa MDSM / ISO 18245" },
                    { "4900", 12, false, true, "Visa MDSM / ISO 18245" },
                    { "5045", 6, false, true, "Visa MDSM / ISO 18245" },
                    { "5200", 9, false, true, "Visa MDSM / ISO 18245" },
                    { "5211", 9, false, true, "Visa MDSM / ISO 18245" },
                    { "5231", 9, false, true, "Visa MDSM / ISO 18245" },
                    { "5251", 9, false, true, "Visa MDSM / ISO 18245" },
                    { "5261", 9, false, true, "Visa MDSM / ISO 18245" },
                    { "5310", 1, false, false, "Visa MDSM / ISO 18245" },
                    { "5311", 21, false, false, "Visa MDSM / ISO 18245" },
                    { "5399", 21, false, false, "Visa MDSM / ISO 18245" },
                    { "5411", 1, false, true, "Visa MDSM / ISO 18245" },
                    { "5422", 1, false, true, "Visa MDSM / ISO 18245" },
                    { "5441", 1, false, true, "Visa MDSM / ISO 18245" },
                    { "5451", 1, false, true, "Visa MDSM / ISO 18245" },
                    { "5462", 2, false, true, "Visa MDSM / ISO 18245" },
                    { "5499", 1, false, true, "Visa MDSM / ISO 18245" },
                    { "5541", 3, false, true, "Visa MDSM / ISO 18245" },
                    { "5611", 5, false, true, "Visa MDSM / ISO 18245" },
                    { "5621", 5, false, true, "Visa MDSM / ISO 18245" },
                    { "5631", 5, false, true, "Visa MDSM / ISO 18245" },
                    { "5641", 5, false, true, "Visa MDSM / ISO 18245" },
                    { "5651", 5, false, true, "Visa MDSM / ISO 18245" },
                    { "5655", 5, false, true, "Visa MDSM / ISO 18245" },
                    { "5661", 5, false, true, "Visa MDSM / ISO 18245" },
                    { "5691", 5, false, true, "Visa MDSM / ISO 18245" },
                    { "5699", 5, false, true, "Visa MDSM / ISO 18245" },
                    { "5712", 9, false, true, "Visa MDSM / ISO 18245" },
                    { "5713", 9, false, true, "Visa MDSM / ISO 18245" },
                    { "5714", 9, false, true, "Visa MDSM / ISO 18245" },
                    { "5719", 9, false, true, "Visa MDSM / ISO 18245" },
                    { "5722", 9, false, true, "Visa MDSM / ISO 18245" },
                    { "5732", 6, false, true, "Visa MDSM / ISO 18245" },
                    { "5734", 11, false, false, "Visa MDSM / ISO 18245" },
                    { "5811", 2, false, true, "Visa MDSM / ISO 18245" },
                    { "5812", 2, false, true, "Visa MDSM / ISO 18245" },
                    { "5813", 2, false, false, "Visa MDSM / ISO 18245" },
                    { "5814", 2, false, true, "Visa MDSM / ISO 18245" },
                    { "5815", 11, false, false, "Visa MDSM / ISO 18245" },
                    { "5816", 8, false, false, "Visa MDSM / ISO 18245" },
                    { "5817", 11, false, false, "Visa MDSM / ISO 18245" },
                    { "5818", 11, false, false, "Visa MDSM / ISO 18245" },
                    { "5912", 7, false, true, "Visa MDSM / ISO 18245" },
                    { "5942", 15, false, false, "Visa MDSM / ISO 18245" },
                    { "5943", 15, false, false, "Visa MDSM / ISO 18245" },
                    { "5946", 6, false, true, "Visa MDSM / ISO 18245" },
                    { "5977", 7, false, true, "Visa MDSM / ISO 18245" },
                    { "5999", 21, false, false, "Visa MDSM / ISO 18245" },
                    { "6010", 19, false, true, "Visa MDSM / ISO 18245" },
                    { "6011", 19, false, true, "Visa MDSM / ISO 18245" },
                    { "6012", 21, false, false, "Visa MDSM / ISO 18245" },
                    { "6051", 21, false, false, "Visa MDSM / ISO 18245" },
                    { "7299", 21, false, false, "Visa MDSM / ISO 18245" },
                    { "7399", 21, false, false, "Visa MDSM / ISO 18245" },
                    { "7523", 4, false, true, "Visa MDSM / ISO 18245" },
                    { "7832", 8, false, true, "Visa MDSM / ISO 18245" },
                    { "7922", 8, false, true, "Visa MDSM / ISO 18245" },
                    { "7933", 8, false, true, "Visa MDSM / ISO 18245" },
                    { "7941", 8, false, true, "Visa MDSM / ISO 18245" },
                    { "7991", 8, false, true, "Visa MDSM / ISO 18245" },
                    { "7996", 8, false, true, "Visa MDSM / ISO 18245" },
                    { "7997", 11, false, false, "Visa MDSM / ISO 18245" },
                    { "7999", 8, false, false, "Visa MDSM / ISO 18245" },
                    { "8011", 7, false, true, "Visa MDSM / ISO 18245" },
                    { "8021", 7, false, true, "Visa MDSM / ISO 18245" },
                    { "8042", 7, false, true, "Visa MDSM / ISO 18245" },
                    { "8043", 7, false, true, "Visa MDSM / ISO 18245" },
                    { "8062", 7, false, true, "Visa MDSM / ISO 18245" },
                    { "8071", 7, false, true, "Visa MDSM / ISO 18245" },
                    { "8099", 7, false, true, "Visa MDSM / ISO 18245" },
                    { "8211", 15, false, true, "Visa MDSM / ISO 18245" },
                    { "8220", 15, false, true, "Visa MDSM / ISO 18245" },
                    { "8241", 15, false, true, "Visa MDSM / ISO 18245" },
                    { "8244", 15, false, true, "Visa MDSM / ISO 18245" },
                    { "8249", 15, false, true, "Visa MDSM / ISO 18245" },
                    { "8299", 15, false, true, "Visa MDSM / ISO 18245" },
                    { "9222", 16, false, true, "Visa MDSM / ISO 18245" },
                    { "9311", 16, false, true, "Visa MDSM / ISO 18245" },
                    { "9399", 16, false, false, "Visa MDSM / ISO 18245" }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3000");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3001");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3002");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3003");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3004");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3005");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3006");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3007");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3008");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3009");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3010");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3011");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3012");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3013");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3014");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3015");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3016");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3017");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3018");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3019");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3020");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3021");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3022");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3023");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3024");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3025");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3026");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3027");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3028");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3029");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3030");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3031");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3032");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3033");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3034");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3035");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3036");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3037");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3038");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3039");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3040");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3041");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3042");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3043");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3044");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3045");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3046");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3047");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3048");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3049");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3050");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3051");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3052");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3053");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3054");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3055");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3056");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3057");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3058");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3059");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3060");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3061");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3062");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3063");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3064");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3065");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3066");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3067");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3068");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3069");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3070");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3071");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3072");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3073");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3074");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3075");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3076");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3077");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3078");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3079");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3080");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3081");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3082");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3083");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3084");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3085");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3086");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3087");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3088");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3089");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3090");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3091");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3092");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3093");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3094");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3095");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3096");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3097");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3098");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3099");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3100");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3101");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3102");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3103");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3104");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3105");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3106");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3107");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3108");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3109");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3110");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3111");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3112");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3113");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3114");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3115");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3116");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3117");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3118");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3119");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3120");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3121");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3122");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3123");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3124");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3125");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3126");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3127");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3128");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3129");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3130");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3131");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3132");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3133");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3134");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3135");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3136");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3137");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3138");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3139");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3140");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3141");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3142");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3143");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3144");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3145");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3146");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3147");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3148");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3149");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3150");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3151");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3152");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3153");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3154");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3155");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3156");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3157");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3158");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3159");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3160");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3161");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3162");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3163");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3164");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3165");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3166");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3167");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3168");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3169");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3170");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3171");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3172");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3173");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3174");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3175");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3176");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3177");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3178");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3179");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3180");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3181");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3182");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3183");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3184");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3185");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3186");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3187");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3188");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3189");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3190");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3191");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3192");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3193");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3194");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3195");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3196");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3197");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3198");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3199");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3200");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3201");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3202");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3203");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3204");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3205");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3206");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3207");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3208");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3209");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3210");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3211");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3212");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3213");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3214");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3215");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3216");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3217");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3218");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3219");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3220");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3221");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3222");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3223");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3224");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3225");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3226");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3227");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3228");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3229");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3230");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3231");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3232");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3233");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3234");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3235");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3236");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3237");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3238");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3239");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3240");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3241");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3242");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3243");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3244");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3245");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3246");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3247");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3248");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3249");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3250");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3251");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3252");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3253");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3254");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3255");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3256");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3257");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3258");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3259");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3260");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3261");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3262");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3263");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3264");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3265");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3266");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3267");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3268");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3269");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3270");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3271");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3272");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3273");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3274");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3275");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3276");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3277");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3278");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3279");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3280");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3281");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3282");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3283");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3284");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3285");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3286");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3287");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3288");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3289");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3290");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3291");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3292");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3293");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3294");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3295");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3296");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3297");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3298");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3299");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "4111");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "4112");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "4121");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "4131");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "4411");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "4511");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "4582");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "4722");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "4784");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "4789");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "4812");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "4814");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "4829");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "4899");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "4900");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "5045");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "5200");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "5211");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "5231");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "5251");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "5261");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "5310");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "5311");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "5399");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "5411");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "5422");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "5441");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "5451");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "5462");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "5499");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "5541");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "5611");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "5621");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "5631");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "5641");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "5651");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "5655");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "5661");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "5691");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "5699");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "5712");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "5713");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "5714");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "5719");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "5722");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "5732");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "5734");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "5811");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "5812");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "5813");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "5814");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "5815");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "5816");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "5817");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "5818");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "5912");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "5942");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "5943");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "5946");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "5977");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "5999");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "6010");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "6011");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "6012");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "6051");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "7299");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "7399");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "7523");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "7832");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "7922");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "7933");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "7941");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "7991");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "7996");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "7997");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "7999");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "8011");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "8021");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "8042");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "8043");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "8062");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "8071");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "8099");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "8211");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "8220");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "8241");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "8244");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "8249");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "8299");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "9222");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "9311");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "9399");
        }
    }
}

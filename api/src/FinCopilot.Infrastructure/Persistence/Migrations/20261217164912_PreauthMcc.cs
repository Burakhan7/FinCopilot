using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace FinCopilot.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PreauthMcc : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "is_preauth",
                table: "mcc_categories",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.InsertData(
                table: "mcc_categories",
                columns: new[] { "mcc", "category_id", "is_preauth", "is_precise", "source" },
                values: new object[,]
                {
                    { "3351", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3352", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3353", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3354", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3355", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3356", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3357", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3358", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3359", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3360", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3361", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3362", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3363", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3364", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3365", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3366", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3367", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3368", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3369", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3370", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3371", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3372", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3373", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3374", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3375", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3376", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3377", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3378", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3379", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3380", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3381", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3382", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3383", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3384", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3385", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3386", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3387", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3388", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3389", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3390", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3391", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3392", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3393", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3394", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3395", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3396", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3397", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3398", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3399", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3400", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3401", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3402", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3403", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3404", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3405", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3406", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3407", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3408", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3409", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3410", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3411", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3412", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3413", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3414", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3415", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3416", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3417", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3418", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3419", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3420", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3421", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3422", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3423", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3424", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3425", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3426", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3427", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3428", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3429", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3430", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3431", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3432", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3433", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3434", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3435", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3436", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3437", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3438", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3439", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3440", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3441", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3501", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3502", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3503", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3504", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3505", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3506", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3507", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3508", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3509", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3510", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3511", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3512", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3513", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3514", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3515", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3516", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3517", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3518", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3519", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3520", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3521", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3522", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3523", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3524", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3525", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3526", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3527", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3528", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3529", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3530", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3531", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3532", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3533", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3534", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3535", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3536", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3537", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3538", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3539", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3540", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3541", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3542", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3543", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3544", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3545", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3546", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3547", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3548", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3549", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3550", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3551", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3552", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3553", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3554", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3555", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3556", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3557", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3558", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3559", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3560", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3561", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3562", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3563", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3564", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3565", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3566", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3567", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3568", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3569", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3570", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3571", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3572", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3573", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3574", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3575", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3576", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3577", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3578", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3579", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3580", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3581", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3582", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3583", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3584", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3585", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3586", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3587", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3588", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3589", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3590", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3591", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3592", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3593", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3594", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3595", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3596", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3597", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3598", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3599", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3600", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3601", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3602", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3603", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3604", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3605", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3606", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3607", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3608", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3609", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3610", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3611", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3612", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3613", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3614", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3615", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3616", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3617", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3618", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3619", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3620", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3621", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3622", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3623", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3624", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3625", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3626", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3627", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3628", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3629", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3630", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3631", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3632", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3633", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3634", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3635", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3636", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3637", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3638", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3639", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3640", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3641", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3642", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3643", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3644", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3645", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3646", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3647", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3648", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3649", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3650", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3651", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3652", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3653", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3654", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3655", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3656", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3657", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3658", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3659", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3660", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3661", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3662", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3663", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3664", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3665", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3666", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3667", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3668", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3669", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3670", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3671", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3672", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3673", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3674", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3675", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3676", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3677", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3678", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3679", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3680", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3681", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3682", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3683", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3684", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3685", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3686", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3687", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3688", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3689", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3690", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3691", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3692", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3693", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3694", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3695", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3696", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3697", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3698", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3699", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3700", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3701", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3702", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3703", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3704", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3705", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3706", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3707", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3708", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3709", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3710", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3711", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3712", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3713", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3714", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3715", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3716", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3717", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3718", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3719", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3720", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3721", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3722", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3723", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3724", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3725", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3726", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3727", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3728", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3729", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3730", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3731", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3732", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3733", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3734", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3735", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3736", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3737", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3738", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3739", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3740", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3741", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3742", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3743", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3744", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3745", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3746", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3747", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3748", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3749", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3750", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3751", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3752", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3753", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3754", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3755", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3756", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3757", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3758", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3759", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3760", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3761", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3762", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3763", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3764", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3765", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3766", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3767", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3768", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3769", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3770", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3771", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3772", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3773", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3774", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3775", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3776", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3777", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3778", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3779", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3780", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3781", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3782", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3783", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3784", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3785", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3786", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3787", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3788", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3789", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3790", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3791", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3792", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3793", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3794", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3795", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3796", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3797", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3798", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3799", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3800", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3801", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3802", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3803", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3804", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3805", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3806", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3807", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3808", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3809", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3810", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3811", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3812", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3813", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3814", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3815", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3816", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3817", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3818", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3819", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3820", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3821", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3822", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3823", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3824", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3825", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3826", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3827", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3828", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3829", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3830", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3831", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3832", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3833", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3834", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3835", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3836", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3837", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3838", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3839", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3840", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3841", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3842", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3843", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3844", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3845", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3846", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3847", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3848", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3849", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3850", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3851", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3852", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3853", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3854", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3855", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3856", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3857", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3858", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3859", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3860", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3861", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3862", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3863", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3864", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3865", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3866", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3867", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3868", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3869", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3870", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3871", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3872", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3873", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3874", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3875", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3876", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3877", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3878", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3879", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3880", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3881", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3882", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3883", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3884", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3885", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3886", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3887", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3888", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3889", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3890", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3891", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3892", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3893", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3894", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3895", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3896", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3897", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3898", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3899", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3900", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3901", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3902", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3903", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3904", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3905", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3906", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3907", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3908", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3909", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3910", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3911", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3912", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3913", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3914", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3915", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3916", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3917", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3918", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3919", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3920", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3921", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3922", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3923", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3924", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3925", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3926", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3927", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3928", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3929", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3930", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3931", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3932", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3933", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3934", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3935", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3936", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3937", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3938", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3939", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3940", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3941", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3942", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3943", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3944", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3945", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3946", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3947", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3948", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3949", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3950", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3951", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3952", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3953", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3954", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3955", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3956", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3957", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3958", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3959", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3960", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3961", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3962", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3963", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3964", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3965", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3966", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3967", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3968", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3969", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3970", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3971", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3972", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3973", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3974", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3975", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3976", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3977", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3978", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3979", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3980", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3981", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3982", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3983", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3984", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3985", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3986", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3987", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3988", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3989", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3990", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3991", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3992", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3993", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3994", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3995", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3996", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3997", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3998", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "3999", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "5542", 3, true, true, "Visa MDSM / ISO 18245" },
                    { "7011", 10, true, true, "Visa MDSM / ISO 18245" },
                    { "7512", 10, true, true, "Visa MDSM / ISO 18245" }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3351");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3352");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3353");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3354");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3355");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3356");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3357");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3358");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3359");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3360");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3361");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3362");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3363");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3364");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3365");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3366");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3367");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3368");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3369");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3370");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3371");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3372");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3373");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3374");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3375");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3376");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3377");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3378");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3379");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3380");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3381");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3382");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3383");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3384");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3385");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3386");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3387");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3388");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3389");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3390");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3391");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3392");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3393");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3394");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3395");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3396");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3397");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3398");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3399");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3400");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3401");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3402");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3403");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3404");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3405");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3406");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3407");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3408");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3409");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3410");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3411");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3412");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3413");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3414");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3415");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3416");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3417");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3418");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3419");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3420");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3421");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3422");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3423");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3424");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3425");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3426");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3427");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3428");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3429");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3430");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3431");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3432");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3433");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3434");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3435");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3436");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3437");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3438");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3439");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3440");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3441");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3501");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3502");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3503");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3504");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3505");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3506");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3507");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3508");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3509");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3510");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3511");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3512");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3513");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3514");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3515");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3516");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3517");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3518");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3519");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3520");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3521");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3522");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3523");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3524");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3525");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3526");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3527");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3528");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3529");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3530");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3531");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3532");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3533");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3534");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3535");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3536");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3537");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3538");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3539");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3540");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3541");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3542");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3543");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3544");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3545");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3546");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3547");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3548");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3549");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3550");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3551");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3552");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3553");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3554");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3555");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3556");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3557");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3558");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3559");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3560");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3561");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3562");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3563");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3564");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3565");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3566");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3567");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3568");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3569");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3570");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3571");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3572");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3573");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3574");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3575");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3576");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3577");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3578");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3579");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3580");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3581");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3582");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3583");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3584");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3585");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3586");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3587");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3588");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3589");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3590");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3591");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3592");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3593");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3594");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3595");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3596");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3597");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3598");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3599");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3600");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3601");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3602");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3603");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3604");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3605");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3606");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3607");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3608");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3609");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3610");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3611");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3612");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3613");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3614");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3615");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3616");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3617");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3618");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3619");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3620");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3621");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3622");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3623");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3624");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3625");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3626");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3627");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3628");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3629");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3630");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3631");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3632");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3633");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3634");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3635");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3636");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3637");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3638");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3639");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3640");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3641");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3642");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3643");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3644");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3645");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3646");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3647");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3648");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3649");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3650");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3651");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3652");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3653");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3654");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3655");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3656");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3657");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3658");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3659");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3660");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3661");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3662");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3663");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3664");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3665");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3666");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3667");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3668");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3669");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3670");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3671");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3672");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3673");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3674");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3675");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3676");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3677");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3678");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3679");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3680");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3681");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3682");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3683");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3684");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3685");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3686");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3687");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3688");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3689");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3690");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3691");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3692");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3693");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3694");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3695");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3696");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3697");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3698");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3699");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3700");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3701");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3702");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3703");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3704");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3705");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3706");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3707");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3708");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3709");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3710");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3711");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3712");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3713");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3714");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3715");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3716");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3717");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3718");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3719");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3720");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3721");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3722");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3723");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3724");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3725");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3726");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3727");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3728");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3729");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3730");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3731");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3732");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3733");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3734");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3735");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3736");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3737");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3738");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3739");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3740");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3741");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3742");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3743");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3744");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3745");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3746");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3747");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3748");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3749");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3750");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3751");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3752");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3753");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3754");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3755");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3756");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3757");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3758");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3759");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3760");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3761");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3762");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3763");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3764");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3765");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3766");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3767");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3768");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3769");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3770");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3771");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3772");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3773");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3774");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3775");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3776");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3777");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3778");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3779");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3780");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3781");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3782");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3783");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3784");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3785");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3786");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3787");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3788");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3789");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3790");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3791");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3792");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3793");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3794");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3795");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3796");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3797");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3798");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3799");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3800");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3801");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3802");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3803");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3804");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3805");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3806");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3807");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3808");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3809");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3810");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3811");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3812");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3813");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3814");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3815");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3816");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3817");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3818");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3819");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3820");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3821");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3822");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3823");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3824");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3825");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3826");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3827");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3828");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3829");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3830");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3831");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3832");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3833");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3834");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3835");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3836");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3837");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3838");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3839");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3840");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3841");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3842");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3843");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3844");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3845");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3846");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3847");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3848");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3849");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3850");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3851");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3852");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3853");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3854");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3855");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3856");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3857");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3858");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3859");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3860");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3861");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3862");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3863");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3864");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3865");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3866");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3867");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3868");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3869");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3870");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3871");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3872");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3873");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3874");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3875");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3876");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3877");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3878");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3879");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3880");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3881");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3882");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3883");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3884");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3885");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3886");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3887");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3888");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3889");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3890");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3891");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3892");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3893");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3894");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3895");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3896");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3897");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3898");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3899");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3900");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3901");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3902");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3903");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3904");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3905");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3906");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3907");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3908");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3909");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3910");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3911");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3912");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3913");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3914");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3915");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3916");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3917");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3918");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3919");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3920");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3921");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3922");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3923");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3924");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3925");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3926");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3927");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3928");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3929");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3930");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3931");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3932");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3933");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3934");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3935");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3936");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3937");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3938");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3939");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3940");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3941");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3942");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3943");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3944");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3945");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3946");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3947");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3948");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3949");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3950");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3951");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3952");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3953");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3954");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3955");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3956");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3957");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3958");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3959");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3960");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3961");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3962");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3963");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3964");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3965");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3966");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3967");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3968");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3969");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3970");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3971");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3972");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3973");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3974");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3975");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3976");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3977");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3978");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3979");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3980");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3981");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3982");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3983");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3984");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3985");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3986");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3987");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3988");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3989");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3990");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3991");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3992");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3993");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3994");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3995");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3996");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3997");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3998");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "3999");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "5542");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "7011");

            migrationBuilder.DeleteData(
                table: "mcc_categories",
                keyColumn: "mcc",
                keyValue: "7512");

            migrationBuilder.DropColumn(
                name: "is_preauth",
                table: "mcc_categories");
        }
    }
}

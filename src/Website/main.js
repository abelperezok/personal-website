$("#contactForm").submit(function (event) {
    event.preventDefault();
    var $form = $(this);
    var msg = {
        Name: $("input[name=name]", $form).val(),
        Email: $("input[name=email]", $form).val(),
        Message: $("textarea[name=message]", $form).val(),
        Website: $("input[name=website]", $form).val()
    };

    $("#email-alert, #email-error").addClass("d-none");
    $("#send-loading").removeClass("d-none");
    $("#send-static").addClass("d-none");
    $("#form-send").prop("disabled", true);

    $.ajax({
        url: $form.attr("action"),
        type: 'post',
        dataType: 'json',
        contentType: 'application/json',
        data: JSON.stringify(msg),
        timeout: 20000
    }).done(function () {
        $('#email-alert').removeClass("d-none");
        $("input[name=name],input[name=email],textarea[name=message]", $form).val("");
    }).fail(function () {
        $('#email-error').removeClass("d-none");
    }).always(function () {
        $("#send-loading").addClass("d-none");
        $("#send-static").removeClass("d-none");
        $("#form-send").prop("disabled", false);
    });
});

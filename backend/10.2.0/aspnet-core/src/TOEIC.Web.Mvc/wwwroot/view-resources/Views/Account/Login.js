(function () {
  var form = document.getElementById("LoginForm");
  var errBox = document.getElementById("LoginErrorBox");
  var btn = document.getElementById("LoginButton");
  if (!form) return;

  var hashInput = form.querySelector('input[name="returnUrlHash"]');
  if (hashInput) hashInput.value = location.hash || "";

  form.addEventListener("submit", async function (e) {
    e.preventDefault();
    if (errBox) {
      errBox.style.display = "none";
      errBox.textContent = "";
    }
    if (btn) {
      btn.disabled = true;
      btn.textContent = "Đang đăng nhập...";
    }

    try {
      var formData = new FormData(form);
      var body = new URLSearchParams(formData);
      var resp = await fetch(form.getAttribute("action"), {
        method: "POST",
        headers: {
          "Content-Type": "application/x-www-form-urlencoded",
          "X-Requested-With": "XMLHttpRequest"
        },
        body: body.toString(),
        credentials: "same-origin"
      });

      var data = await resp.json().catch(function () { return null; });
      if (resp.ok && data && data.success) {
        window.location.href = data.targetUrl || "/Exams";
        return;
      }

      var msg = (data && data.error && (data.error.details || data.error.message))
        || "Đăng nhập thất bại. Vui lòng kiểm tra lại tên đăng nhập và mật khẩu.";
      if (errBox) {
        errBox.textContent = msg;
        errBox.style.display = "block";
      } else {
        alert(msg);
      }
    } catch (ex) {
      if (errBox) {
        errBox.textContent = "Không thể kết nối máy chủ. Vui lòng thử lại.";
        errBox.style.display = "block";
      }
    } finally {
      if (btn) {
        btn.disabled = false;
        btn.textContent = "Đăng nhập hệ thống";
      }
    }
  });
})();

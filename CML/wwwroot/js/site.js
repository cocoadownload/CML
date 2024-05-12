// Please see documentation at https://learn.microsoft.com/aspnet/core/client-side/bundling-and-minification
// for details on configuring this project to bundle and minify static web assets.

// Write your JavaScript code.

//function updateDateTime() {
//    const now = new Date();
//    let options = { year: 'numeric', month: 'numeric', day: 'numeric', hour: 'numeric', minute: 'numeric' };
//    document.querySelector('#datetime').textContent = new Intl.DateTimeFormat('fa-IR', options).format(now);
//}

//setInterval(updateDateTime, 1000);

$("#menu-toggle").click(function (e) {
    e.preventDefault();
    $(".wrapper").toggleClass("toggled");
});
$(document).ready(function () {
    Fancybox.bind('[class="fancybox"]', {
        compact: true,
        contentClick: "iterateZoom",
        Images: {
            Panzoom: {
                maxScale: 7,
            },
        },
        Toolbar: {
            display: {
                left: [
                    "infobar",
                ],
                middle: [],
                right: [
                    "iterateZoom",
                    "rotateCCW",
                    "rotateCW",
                    "flipX",
                    "flipY",
                    "download",
                    "thumbs",
                    "close",
                ],
            }
        }
    });
});
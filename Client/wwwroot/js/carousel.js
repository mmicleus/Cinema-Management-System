// Starts a Bootstrap carousel's automatic slideshow.
// Bootstrap only auto-starts carousels that exist when the page first loads; Blazor renders the
// slides later, so the page calls this once the slides are on screen.
window.cinemaCarousel = {
    start: function (id) {
        var el = document.getElementById(id);
        if (!el || !window.bootstrap) return;

        var carousel = bootstrap.Carousel.getOrCreateInstance(el, { interval: 5000, pause: 'hover', wrap: true });
        carousel.cycle();
    }
};

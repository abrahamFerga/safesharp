fn main() {
    let mut n = 1;
    let mut f = || n += 1;
    let mut g = || n -= 1;
    f();
    g();
}

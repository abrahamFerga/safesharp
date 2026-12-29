fn main() {
    let mut n = 1;
    let f = || n + 0;
    n = 2;
    println!("{} {}", f(), n);
}

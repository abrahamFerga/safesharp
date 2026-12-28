fn both(f: &mut dyn FnMut(), g: &mut dyn FnMut()) {
    f();
    g();
}

fn outer(f: &mut dyn FnMut()) {
    both(f, f);
}

fn main() {
    let mut n = 0;
    outer(&mut || n += 1);
    println!("{}", n);
}
